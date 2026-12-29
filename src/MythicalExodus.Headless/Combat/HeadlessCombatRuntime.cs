using System.Text.Json;
using System.Security.Cryptography;
using MythicalExodus.Application.Calculations;
using MythicalExodus.Application.Actions;
using MythicalExodus.Application.Characters;
using MythicalExodus.Application.Economy;
using MythicalExodus.Application.Resources;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Time;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using System.Text;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Progression;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Combat.WeaponArts;
using MythicalExodus.Infrastructure.Content;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Headless.Combat;

/// <summary>
/// Composition root for the headless Mythical Exodus combat runtime.
/// It restores logical time from durable combatant state and wires one shared
/// temporal store into impact consumers and the temporal simulation coordinator.
/// </summary>
public sealed class HeadlessCombatRuntime : IDisposable
{
    private readonly ManualGameClock _clock;
    private readonly decimal _ticksPerSecond;
    private readonly ActionExecutionRuntime _actionRuntime;
    private readonly CombatEncounterActionScheduler _actionScheduler;
    private readonly LegacyQueuedCombatActionCompatibilityPolicy _legacyQueuedActions;
    private readonly PlayerCombatActionAdmissionPolicy _playerActionAdmission;
    private readonly ICombatRuntimeCheckpointStore _runtimeCheckpointStore;
    private readonly IGameSaveLifecycle _saveLifecycle;
    private IPlayerSaveSafetyAuthority? _saveSafetyAuthority;
    private int _checkpointSuppressionDepth;
    private readonly CombatActionInputRouter _actionInputs;
    private readonly CombatSpatialSimulation _spatialSimulation;
    private readonly CombatWeaponImpactLedger _weaponImpactLedger;
    private readonly CombatContactRearmTracker _contactRearmTracker;
    private readonly Dictionary<string, WeaponMotionAssetIdentity> _weaponMotionAssets = new(StringComparer.Ordinal);
    private readonly Dictionary<EntityId, CombatBodyCollisionMap> _bodyCollisionMaps = [];
    private readonly ICombatTemporalStateStore _stateStore;
    private readonly object _identityGate = new();
    private readonly IPlayerCharacterRepository _playerCharacters;
    private readonly IPlayerCharacterRepository _playerCharacterRepository;
    private readonly ISoulWalletRepository _soulWallets;
    private readonly IPlayerEnergyStateRepository _playerEnergies;
    private readonly MythicalExodus.Application.Economy.ISoulWalletReader _soulWalletReader;
    private readonly IPlayerEnergyStateReader _playerEnergyReader;
    private readonly PlayerEnergyStateService _playerEnergyService;
    private readonly PlayerCharacterCreationService? _playerCharacterCreationService;
    private readonly SoulRewardService? _soulRewardService;
    private readonly CombatantRegistrationService _combatantRegistration;
    private readonly CombatImpactResolutionCoordinator _impactResolver;
    private readonly CombatDefenseResponseResolver _defenseResponseResolver = new();
    private readonly CombatSimulationStepCoordinator _stepCoordinator;
    private SimulationInstant? _pendingCheckpointInstant;
    private PendingCombatTickJournal? _pendingTickJournal;
    private Func<Result<IReadOnlyList<CombatImpactResolutionResult>>>? _pendingImpactRetry;
    private readonly HeadlessMuertebenditaEligibilitySink _eligibilitySink;
    private readonly HeadlessCombatImpactEventSink _eventSink;

    /// <summary>Opens a legacy JSON save file without changing its storage format.</summary>
    public HeadlessCombatRuntime(
        string saveFilePath,
        decimal ticksPerSecond,
        IPlayerSaveSafetyAuthority? saveSafetyAuthority = null,
        IPlayerEnergyMutationAuthority? energyMutationAuthority = null,
        ISoulRewardAuthority? soulRewardAuthority = null)
        : this(new JsonCombatTemporalStateStore(saveFilePath, playerOnlyPersistence: true), ticksPerSecond, saveSafetyAuthority, energyMutationAuthority, soulRewardAuthority)
    {
    }

    /// <summary>
    /// Opens a SQLite save slot. If the slot is new and a legacy JSON path is supplied,
    /// the validated legacy document is imported without deleting the original file.
    /// </summary>
    public HeadlessCombatRuntime(
        string databasePath,
        string slotId,
        decimal ticksPerSecond,
        string? legacyJsonPath = null,
        IPlayerSaveSafetyAuthority? saveSafetyAuthority = null,
        IPlayerEnergyMutationAuthority? energyMutationAuthority = null,
        ISoulRewardAuthority? soulRewardAuthority = null)
        : this(new SqliteCombatTemporalStateStore(databasePath, slotId, legacyJsonPath, playerOnlyPersistence: true), ticksPerSecond, saveSafetyAuthority, energyMutationAuthority, soulRewardAuthority)
    {
    }

    /// <summary>Opens the modular player-owned .sav runtime. Combat encounter state remains transient.</summary>
    public HeadlessCombatRuntime(
        string saveDirectoryPath,
        string slotId,
        decimal ticksPerSecond,
        IPlayerSaveSafetyAuthority saveSafetyAuthority,
        IPlayerEnergyMutationAuthority? energyMutationAuthority = null,
        ISoulRewardAuthority? soulRewardAuthority = null)
        : this(ModularPlayerSaveRuntimeFactory.Open(saveDirectoryPath, slotId, saveSafetyAuthority),
            ticksPerSecond, saveSafetyAuthority, energyMutationAuthority, soulRewardAuthority)
    {
    }

    private HeadlessCombatRuntime(
        JsonCombatTemporalStateStore durableStore,
        decimal ticksPerSecond,
        IPlayerSaveSafetyAuthority? saveSafetyAuthority,
        IPlayerEnergyMutationAuthority? energyMutationAuthority = null,
        ISoulRewardAuthority? soulRewardAuthority = null)
        : this(durableStore, durableStore, durableStore, durableStore, durableStore, durableStore,
            durableStore, null, ticksPerSecond, saveSafetyAuthority, energyMutationAuthority, soulRewardAuthority)
    {
    }

    private HeadlessCombatRuntime(
        ModularPlayerCombatRuntimeStore modularStore,
        decimal ticksPerSecond,
        IPlayerSaveSafetyAuthority saveSafetyAuthority,
        IPlayerEnergyMutationAuthority? energyMutationAuthority = null,
        ISoulRewardAuthority? soulRewardAuthority = null)
        : this(modularStore, modularStore, modularStore, modularStore, modularStore, modularStore,
            modularStore, modularStore, ticksPerSecond, saveSafetyAuthority, energyMutationAuthority, soulRewardAuthority)
    {
    }

    private HeadlessCombatRuntime(
        ICombatTemporalStateStore stateStore,
        IPlayerCharacterRepository playerCharacters,
        ISoulWalletRepository soulWallets,
        IPlayerEnergyStateRepository playerEnergies,
        IGameSaveLifecycle saveLifecycle,
        ICombatRuntimeCheckpointStore runtimeCheckpointStore,
        IGameSaveTransactionStore? saveTransactionStore,
        IPlayerCombatSurvivalStateRepository? combatSurvivalRepository,
        decimal ticksPerSecond,
        IPlayerSaveSafetyAuthority? saveSafetyAuthority,
        IPlayerEnergyMutationAuthority? energyMutationAuthority = null,
        ISoulRewardAuthority? soulRewardAuthority = null)
    {
        ArgumentNullException.ThrowIfNull(stateStore);
        ArgumentNullException.ThrowIfNull(playerCharacters);
        ArgumentNullException.ThrowIfNull(soulWallets);
        ArgumentNullException.ThrowIfNull(playerEnergies);
        ArgumentNullException.ThrowIfNull(saveLifecycle);
        ArgumentNullException.ThrowIfNull(runtimeCheckpointStore);
        _ticksPerSecond = ticksPerSecond;
        var settings = new CombatTemporalSettings(ticksPerSecond);
        if (stateStore is JsonCombatTemporalStateStore legacyStore)
            legacyStore.ConfigureTickRate(settings.TicksPerSecond);
        _stateStore = stateStore;
        _runtimeCheckpointStore = runtimeCheckpointStore;
        _saveLifecycle = saveLifecycle;
        _saveSafetyAuthority = saveSafetyAuthority;
        _playerCharacters = playerCharacters;
        _soulWallets = soulWallets;
        _playerEnergies = playerEnergies;
        _soulWalletReader = new SoulWalletReadOnlyView(soulWallets);
        _playerEnergyReader = new PlayerEnergyReadOnlyView(playerEnergies);
        _playerEnergyService = new PlayerEnergyStateService(playerEnergies, mutationAuthority: energyMutationAuthority);
        _playerCharacterCreationService = saveTransactionStore is IPlayerCharacterCreationTransactionStore creationStore
            ? new PlayerCharacterCreationService(creationStore)
            : null;
        _soulRewardService = saveTransactionStore is IPlayerSoulRewardTransactionStore rewardTransactions && soulRewardAuthority is not null
            ? new SoulRewardService(_soulWalletReader, rewardTransactions, soulRewardAuthority)
            : null;

        _clock = new ManualGameClock(_stateStore.CurrentInstant);
        // Operational combat checkpoints are diagnostic records only. A new player
        // session never rehydrates scheduler, action, spatial, contact, or pending-tick
        // state from a previous process. The durable player snapshot supplies the clock
        // and authoritative persisted domains; an interrupted encounter is discarded.
        _actionRuntime = new ActionExecutionRuntime(_clock.Now.Tick);
        _actionScheduler = new CombatEncounterActionScheduler(_actionRuntime);
        _legacyQueuedActions = new LegacyQueuedCombatActionCompatibilityPolicy();
        _playerActionAdmission = new PlayerCombatActionAdmissionPolicy(_actionScheduler);
        _spatialSimulation = new CombatSpatialSimulation(_clock.Now.Tick);
        _weaponImpactLedger = new CombatWeaponImpactLedger();
        _contactRearmTracker = new CombatContactRearmTracker();

        _actionInputs = new CombatActionInputRouter(_actionScheduler);
        _combatantRegistration = new CombatantRegistrationService(_stateStore, () => Now, saveTransactionStore: saveTransactionStore, combatSurvivalRepository: combatSurvivalRepository);
        _playerCharacterRepository = new RoleAwarePlayerCharacterRepository(
            _playerCharacters, _stateStore, _combatantRegistration,
            enforceAtomicProfileWrites: saveTransactionStore is IPlayerCharacterCreationTransactionStore, _identityGate);

        var calculationCoordinator = new CalculationCoordinator();
        _eligibilitySink = new HeadlessMuertebenditaEligibilitySink();
        _eventSink = new HeadlessCombatImpactEventSink();

        // The same in-memory temporal store receives resolved impact state and temporal commits.
        CombatImpactConsumerRegistration.Register(
            calculationCoordinator,
            _stateStore,
            _eligibilitySink,
            _eventSink);

        _impactResolver = new CombatImpactResolutionCoordinator(calculationCoordinator);
        var temporalCoordinator = new CombatTemporalCoordinator(_clock, _stateStore, settings);
        _stepCoordinator = new CombatSimulationStepCoordinator(temporalCoordinator);

        _actionScheduler.SetExternalMutationGuard(() =>
            _checkpointSuppressionDepth > 0 || _pendingTickJournal is null);
        _spatialSimulation.SetExternalMutationGuard(() =>
            _checkpointSuppressionDepth > 0 || _pendingTickJournal is null);
        _actionScheduler.StateChanged += OnActionSchedulerStateChanged;
        _spatialSimulation.StateChanged += PersistRuntimeCheckpointIfAllowed;
        _weaponImpactLedger.StateChanged += PersistRuntimeCheckpointIfAllowed;
        _contactRearmTracker.StateChanged += PersistRuntimeCheckpointIfAllowed;
        // Replace any legacy persisted combat checkpoint with an empty, non-resumable session baseline.
        PersistRuntimeCheckpointIfAllowed();
    }

    /// <summary>
    /// Creates a headless runtime whose save authorization is bound to the host's
    /// authoritative world-safety state. No save can be authorized by this factory
    /// without a world-state provider.
    /// </summary>
    public static HeadlessCombatRuntime CreateWithWorldSafety(
        string saveFilePath,
        decimal ticksPerSecond,
        MythicalExodus.Headless.Persistence.IHeadlessPlayerSaveSafetyState worldSafetyState,
        IPlayerEnergyMutationAuthority? energyMutationAuthority = null,
        ISoulRewardAuthority? soulRewardAuthority = null)
    {
        ArgumentNullException.ThrowIfNull(worldSafetyState);
        var runtime = new HeadlessCombatRuntime(
            new JsonCombatTemporalStateStore(saveFilePath, playerOnlyPersistence: true), ticksPerSecond,
            saveSafetyAuthority: null, energyMutationAuthority: energyMutationAuthority, soulRewardAuthority: soulRewardAuthority);
        runtime.BindWorldSafetyAuthority(worldSafetyState);
        return runtime;
    }

    /// <summary>Creates the modular .sav runtime with authoritative world-safety authorization.</summary>
    public static HeadlessCombatRuntime CreateModularWithWorldSafety(
        string saveDirectoryPath,
        string slotId,
        decimal ticksPerSecond,
        MythicalExodus.Headless.Persistence.IHeadlessPlayerSaveSafetyState worldSafetyState,
        IPlayerEnergyMutationAuthority? energyMutationAuthority = null,
        ISoulRewardAuthority? soulRewardAuthority = null)
    {
        ArgumentNullException.ThrowIfNull(worldSafetyState);
        var authority = new DeferredPlayerSaveSafetyAuthority();
        var store = ModularPlayerSaveRuntimeFactory.Open(saveDirectoryPath, slotId, authority);
        var runtime = new HeadlessCombatRuntime(store, ticksPerSecond, authority, energyMutationAuthority, soulRewardAuthority);
        authority.Bind(new MythicalExodus.Headless.Persistence.HeadlessPlayerSaveSafetyAuthority(
            () => runtime.IsCombatInProgress, worldSafetyState));
        return runtime;
    }

    private sealed class DeferredPlayerSaveSafetyAuthority : IPlayerSaveSafetyAuthority
    {
        private IPlayerSaveSafetyAuthority? _inner;
        public void Bind(IPlayerSaveSafetyAuthority authority) =>
            _inner = authority ?? throw new ArgumentNullException(nameof(authority));
        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() =>
            (_inner ?? throw new InvalidOperationException("The modular save authority has not been bound."))
            .EvaluateCombatCompletion();
        public PlayerSaveAuthorizationDecision EvaluateRestSave() =>
            (_inner ?? throw new InvalidOperationException("The modular save authority has not been bound."))
            .EvaluateRestSave();
    }

    private void BindWorldSafetyAuthority(
        MythicalExodus.Headless.Persistence.IHeadlessPlayerSaveSafetyState worldSafetyState)
    {
        // The runtime is immutable after construction except for this one-time
        // authority binding performed by the factory before it is returned.
        _saveSafetyAuthority = new MythicalExodus.Headless.Persistence.HeadlessPlayerSaveSafetyAuthority(
            () => IsCombatInProgress, worldSafetyState);
    }

    /// <summary>
    /// Loads strict, version-matched authored weapon motion content for use by
    /// scheduled geometry impacts and weapon-clash detection. Missing ticks are
    /// never synthesized by the loader or runtime.
    /// </summary>
    public IReadOnlyDictionary<string, CombatWeaponPoseTrack> LoadWeaponMotionTracks(
        string motionAssetPath,
        WeaponArtDefinition weaponArt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(motionAssetPath);
        ArgumentNullException.ThrowIfNull(weaponArt);
        var contentHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(motionAssetPath)));
        var identity = new WeaponMotionAssetIdentity(weaponArt.Id.Value, weaponArt.Version, contentHash);
        if (_weaponMotionAssets.TryGetValue(identity.AssetId, out var previous) && previous != identity)
            throw new InvalidDataException(
                $"Weapon-motion asset '{identity.AssetId}' does not match the version and content hash recorded in this save.");
        var tracks = new JsonWeaponMotionCatalog().Load(motionAssetPath, weaponArt);
        _weaponMotionAssets[identity.AssetId] = identity;
        PersistRuntimeCheckpointIfAllowed();
        return tracks;
    }

    private static object DescribeLocalShape(ICombatLocalCollisionShape shape) => shape switch
    {
        CombatLocalSphere sphere => new
        {
            Type = "sphere",
            sphere.Center,
            sphere.Radius
        },
        CombatLocalCapsule capsule => new
        {
            Type = "capsule",
            capsule.Start,
            capsule.End,
            capsule.Radius
        },
        _ => throw new InvalidDataException("A tick intent contains an unsupported local collision shape.")
    };

    private static string ComputeTickInputFingerprint(
        IReadOnlyList<CombatImpactResolutionRequest> requests,
        IReadOnlyList<long>? scheduledActionInstanceIds,
        IReadOnlyList<CombatBlockInputIntent?>? defenderBlockIntents,
        IReadOnlyList<ScheduledCombatGeometryImpactRequest>? geometryRequests,
        IReadOnlyList<ScheduledCombatWeaponImpactRequest>? weaponGeometryRequests)
    {
        var canonical = JsonSerializer.SerializeToUtf8Bytes(new
        {
            RequestFingerprints = requests.Select(request => request.ContentFingerprint).ToArray(),
            ScheduledActionInstanceIds = scheduledActionInstanceIds,
            DefenderBlockIntents = defenderBlockIntents,
            GeometryRequests = geometryRequests?.Select(request => new
            {
                request.ActionInstanceId,
                RequestFingerprint = request.ImpactRequest.ContentFingerprint,
                AttackerShapes = request.AttackerProfile.Shapes.Select(DescribeLocalShape).ToArray(),
                DefenderShapes = request.DefenderProfile.Shapes.Select(DescribeLocalShape).ToArray(),
                request.DefenderBlockIntent
            }).ToArray(),
            WeaponGeometryRequests = weaponGeometryRequests?.Select(request => new
            {
                request.ActionInstanceId,
                RequestFingerprint = request.ImpactRequest.ContentFingerprint,
                WeaponParts = request.WeaponProfile.Parts.Select(part => new
                {
                    part.Id,
                    Shape = DescribeLocalShape(part.Shape)
                }).ToArray(),
                request.WeaponProfile.SubstepsPerTick,
                request.WeaponProfile.SubstepThresholdMeters,
                PoseActionId = request.PoseTrack.ActionId.Value,
                PoseKeyframes = request.PoseTrack.Keyframes.Select(keyframe => new
                {
                    keyframe.ElapsedTick,
                    keyframe.Pose.Origin,
                    keyframe.Pose.Right,
                    keyframe.Pose.Up,
                    keyframe.Pose.Forward,
                    keyframe.EdgeDirection,
                    keyframe.PointAxis
                }).ToArray(),
                DefenderShapes = request.DefenderProfile.Shapes.Select(DescribeLocalShape).ToArray(),
                DefenderBodyZones = request.DefenderBodyMap?.Zones.Select(zone => new
                {
                    zone.Id,
                    Shape = DescribeLocalShape(zone.Shape)
                }).ToArray(),
                request.DefenderBlockIntent,
                request.ExecutionQuality
            }).ToArray()
        });
        return Convert.ToHexString(SHA256.HashData(canonical));
    }

    private static Guid CreateDeterministicTickId(long tick, long durationTicks)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(
            $"MythicalExodus/CombatTick/v1/{tick}/{durationTicks}"));
        return new Guid(bytes.AsSpan(0, 16));
    }

    private static Guid CreateDeterministicImpactId(Guid tickId, int ordinal)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(
            $"MythicalExodus/CombatImpact/v1/{tickId:N}/{ordinal}"));
        return new Guid(bytes.AsSpan(0, 16));
    }

    private enum CombatTickJournalPhase { ImpactPending = 0, TemporalPending = 1 }

    private sealed record PendingCombatTickJournal(
        Guid TickId, long Tick, long DurationTicks, CombatTickJournalPhase Phase,
        IReadOnlyList<Guid> ImpactIds, IReadOnlyList<string> RequestFingerprints,
        string TickInputFingerprint);

    private sealed record WeaponMotionAssetIdentity(string AssetId, int Version, string ContentHash);

    private sealed record PersistedCombatRuntimeCheckpoint(
        CombatEncounterActionSchedulerState Scheduler,
        CombatSpatialSimulationSnapshot Spatial,
        CombatWeaponImpactLedgerSnapshot WeaponImpactLedger,
        CombatContactRearmSnapshot ContactRearm,
        IReadOnlyList<WeaponMotionAssetIdentity>? WeaponMotionAssets = null,
        PendingCombatTickJournal? PendingTickJournal = null,
        int? SchemaVersion = null,
        LegacyQueuedCombatActionPolicyState? LegacyQueuedActions = null,
        PlayerCombatActionAdmissionPolicyState? PlayerActionAdmission = null,
        MythicalExodus.Application.Actions.ActionExecutionRuntimeState? ActionRuntime = null);

    private void EnsurePlayerIdentityRoleCompatibility(EntityId entityId, CombatantRole role)
    {
        if (role != CombatantRole.Player && _playerCharacters.Load(entityId) is not null)
            throw new InvalidOperationException(
                $"Entity '{entityId}' is already owned by a saved player character and cannot be registered as {role}.");
    }

    private void EnsureNoPendingTickRosterMutation()
    {
        if (_pendingTickJournal is not null)
            throw new InvalidOperationException("The combatant roster is locked while a durable combat tick is pending.");
    }

    private IDisposable SuppressRuntimeCheckpointPersistence()
    {
        _checkpointSuppressionDepth++;
        return new CheckpointSuppression(this);
    }

    private void OnActionSchedulerStateChanged()
    {
        // The first committed player action enters combat before any checkpoint can be written.
        if (!_saveLifecycle.IsCombatInProgress && _actionScheduler.GetAllActiveActions().Count > 0)
            _saveLifecycle.BeginCombat();

        PersistRuntimeCheckpointIfAllowed();
    }

    private void PersistRuntimeCheckpointIfAllowed()
    {
        if (_checkpointSuppressionDepth > 0) return;
        var checkpoint = new PersistedCombatRuntimeCheckpoint(
            _actionScheduler.CaptureState(), _spatialSimulation.CaptureState(),
            _weaponImpactLedger.CaptureState(), _contactRearmTracker.CaptureState(),
            _weaponMotionAssets.Values.OrderBy(asset => asset.AssetId, StringComparer.Ordinal).ToArray(),
            _pendingTickJournal,
            SchemaVersion: 4,
            ActionRuntime: _actionRuntime.CaptureState(),
            LegacyQueuedActions: _legacyQueuedActions.CaptureState(),
            PlayerActionAdmission: _playerActionAdmission.CaptureState());
        _runtimeCheckpointStore.SaveRuntimeCheckpoint(JsonSerializer.Serialize(checkpoint));
    }

    private void PersistTemporalPendingCheckpoint(SimulationInstant instant)
    {
        if (_pendingTickJournal is { } journal)
            _pendingTickJournal = journal with { Phase = CombatTickJournalPhase.TemporalPending };
        PersistRuntimeCheckpoint(instant);
    }

    private void PersistRuntimeCheckpoint(SimulationInstant completedInstant)
    {
        var checkpoint = new PersistedCombatRuntimeCheckpoint(
            _actionScheduler.CaptureState(), _spatialSimulation.CaptureState(),
            _weaponImpactLedger.CaptureState(), _contactRearmTracker.CaptureState(),
            _weaponMotionAssets.Values.OrderBy(asset => asset.AssetId, StringComparer.Ordinal).ToArray(),
            _pendingTickJournal,
            SchemaVersion: 4,
            LegacyQueuedActions: _legacyQueuedActions.CaptureState(),
            PlayerActionAdmission: _playerActionAdmission.CaptureState(),
            ActionRuntime: _actionRuntime.CaptureState());
        _runtimeCheckpointStore.SaveRuntimeCheckpoint(JsonSerializer.Serialize(checkpoint), completedInstant);
    }

    private sealed class CheckpointSuppression(HeadlessCombatRuntime owner) : IDisposable
    {
        private HeadlessCombatRuntime? _owner = owner;
        public void Dispose()
        {
            if (_owner is null) return;
            _owner._checkpointSuppressionDepth--;
            _owner = null;
        }
    }

    /// <summary>True while the current encounter is suspending durable player-save writes.</summary>
    public bool IsCombatInProgress => _saveLifecycle.IsCombatInProgress;

    /// <summary>Explicitly enters the encounter save boundary before combat begins.</summary>
    public void BeginCombat() => _saveLifecycle.BeginCombat();

    /// <summary>Commits the final encounter state after all combat work has resolved.</summary>
    public void CompleteCombat()
    {
        if (_stateStore.GetPendingImpactOutbox().Count > 0)
            throw new InvalidOperationException(
                "A combat encounter cannot complete while impact events remain undelivered.");

        if (_pendingTickJournal is not null || _pendingImpactRetry is not null ||
            _stepCoordinator.HasPendingTemporalPhase)
            throw new InvalidOperationException("A combat encounter cannot be saved while an impact or temporal phase is pending.");

        var schedulerState = _actionScheduler.CaptureState();
        if (schedulerState.ActiveActions.Count > 0 || schedulerState.PendingActions is { Count: > 0 })
            throw new InvalidOperationException("A combat encounter cannot be saved while scheduled or queued combat actions remain.");

        var authorization = _saveSafetyAuthority?.EvaluateCombatCompletion()
            ?? PlayerSaveAuthorizationDecision.Rejected(
                "The host has not configured an authoritative combat-completion and world-safety provider.");
        if (!authorization.IsAuthorized)
            throw new InvalidOperationException(
                authorization.Reason ?? "The host has not authorized completion of this combat encounter.");

        _saveLifecycle.CompleteCombat();
    }

    /// <summary>Commits a player snapshot at a rest point outside combat.</summary>
    public void SaveAtRest()
    {
        if (_pendingTickJournal is not null || _pendingImpactRetry is not null ||
            _stepCoordinator.HasPendingTemporalPhase)
            throw new InvalidOperationException("A rest save cannot be created while a combat tick is pending.");

        var authorization = _saveSafetyAuthority?.EvaluateRestSave()
            ?? PlayerSaveAuthorizationDecision.Rejected(
                "The host has not configured an authoritative player/world safety provider.");
        if (!authorization.IsAuthorized)
            throw new InvalidOperationException(
                authorization.Reason ?? "The host has not authorized a save at this location.");

        _saveLifecycle.SaveAtRest();
    }

    public SimulationInstant Now => _clock.Now;

    /// <summary>Combat adapter sharing the host's deterministic logical clock and generic action runtime.</summary>
    public CombatEncounterActionScheduler Actions => _actionScheduler;

    /// <summary>Actor-neutral immediate input router. Player discrete commands should use PlayerActions.</summary>
    public CombatActionInputRouter ActionInputs => _actionInputs;

    /// <summary>COMBAT-010 player admission policy with separately persisted pending intents.</summary>
    public PlayerCombatActionAdmissionPolicy PlayerActions => _playerActionAdmission;

    /// <summary>Authoritative decimal spatial state and root-motion simulation.</summary>
    public CombatSpatialSimulation Spatial => _spatialSimulation;

    /// <summary>Player-character repository sharing the same atomic save document as combat state.</summary>
    public IPlayerCharacterRepository PlayerCharacters => _playerCharacterRepository;

    /// <summary>
    /// Creates a new player and atomically persists its class baseline, initial Soul
    /// wallet and derived basic/higher-energy pools. Legacy save backends do not support
    /// this cross-domain creation transaction and fail closed.
    /// </summary>
    public Result<PlayerCharacterCreationResult> CreatePlayerCharacter(
        EntityId playerId,
        PlayerClass playerClass,
        long initialSoulBalance)
    {
        if (_playerCharacterCreationService is null)
            return Result<PlayerCharacterCreationResult>.Failure(new GameError(
                "character.creation.transaction_unavailable",
                "Atomic player creation requires the modular player-save transaction store."));

        lock (_identityGate)
        {
            if (_stateStore.TryGet(playerId, out _))
                return Result<PlayerCharacterCreationResult>.Failure(new GameError(
                    "character.creation.identity_in_use",
                    "The requested identity is already registered in the combat runtime."));
            return _playerCharacterCreationService.Create(playerId, playerClass, initialSoulBalance);
        }
    }

    /// <summary>Read-only player Soul wallet access. Mutations are not exposed by the runtime facade.</summary>
    public MythicalExodus.Application.Economy.ISoulWalletReader SoulWallets => _soulWalletReader;

    /// <summary>Read-only player energy access. Mutations must use the runtime's authorized commands.</summary>
    public IPlayerEnergyStateReader PlayerEnergies => _playerEnergyReader;

    /// <summary>
    /// Credits a host-verified reward. The modular save store consumes the receipt
    /// and advances the wallet in one durable compare-and-swap transaction.
    /// </summary>
    public Result<SoulWallet> CreditSoulReward(SoulRewardReceipt receipt) =>
        _soulRewardService?.Credit(receipt) ??
        Result<SoulWallet>.Failure(new GameError(
            "souls.reward.authority_unavailable",
            "Soul rewards require both a modular receipt-capable save store and an injected host reward authority."));

    /// <summary>Spends energy through the runtime-owned revision-checked application service.</summary>
    public Result<PlayerEnergyState> SpendPlayerEnergy(EntityId playerId, PlayerEnergyType energy, decimal amount) =>
        _playerEnergyService.Spend(playerId, energy, amount);

    /// <summary>Restores unlocked energy pools only when the injected host authority confirms a safe rest.</summary>
    public Result<PlayerEnergyState> RestorePlayerEnergyAtRest(EntityId playerId) =>
        _playerEnergyService.RestoreAtRest(playerId);

    /// <summary>Unlocks a higher-energy specialization only when the injected host authority confirms its mission.</summary>
    public Result<PlayerEnergyState> UnlockPlayerSpecialization(
        EntityId playerId, PlayerEnergyType energy, decimal initialCurrent) =>
        _playerEnergyService.UnlockAfterSpecialization(playerId, energy, initialCurrent);

    // Test-only access. These writers are intentionally not part of the public runtime API.
    internal ISoulWalletRepository SoulWalletRepository => _soulWallets;
    internal IPlayerEnergyStateRepository PlayerEnergyRepository => _playerEnergies;

    public ProgressionCostCalculator ProgressionCosts => _combatantRegistration.ProgressionCosts;

    public IReadOnlyList<CombatTemporalState> ActiveCombatants =>
        _stateStore.GetActiveCombatants();

    public IReadOnlyList<CombatTemporalState> AllCombatants =>
        _stateStore.GetAllCombatants();

    public IReadOnlyList<CombatImpactResolutionResult> PublishedImpacts =>
        _eventSink.Snapshot();

    public bool IsMuertebenditaEligible(EntityId entityId) =>
        _eligibilitySink.IsEligible(entityId);

    /// <summary>Retries durable impact notifications without applying damage again.</summary>
    public int RetryImpactOutbox() =>
        new CombatImpactOutboxDispatcher(_stateStore, _eligibilitySink, _eventSink).DispatchPending();

    /// <summary>
    /// Low-level registration for tests/adapters that already own a complete
    /// temporal state. Gameplay entities should use the CombatantDefinition
    /// overload so statistics and resources are composed authoritatively.
    /// </summary>
    public void RegisterCombatant(CombatTemporalState state)
    {
        lock (_identityGate)
        {
            ArgumentNullException.ThrowIfNull(state);
            if (_playerCharacters.Load(state.EntityId) is not null)
                throw new InvalidOperationException(
                    $"Entity '{state.EntityId}' belongs to a saved player character; low-level registration requires an explicit combatant role.");

            RegisterCombatantTemporalState(state);
        }
    }

    /// <summary>
    /// Low-level registration with an explicit role so tests/adapters can also
    /// participate in action scheduling when they supply a prebuilt temporal state.
    /// </summary>
    public void RegisterCombatant(CombatTemporalState state, CombatantRole role)
    {
        lock (_identityGate)
        {
            ArgumentNullException.ThrowIfNull(state);
            EnsurePlayerIdentityRoleCompatibility(state.EntityId, role);
            RegisterCombatantTemporalState(state);
            if (!_actionScheduler.IsRegistered(state.EntityId))
                _actionScheduler.RegisterCombatant(state.EntityId, role);
            PersistRuntimeCheckpointIfAllowed();
        }
    }

    private void RegisterCombatantTemporalState(CombatTemporalState state)
    {
        EnsureNoPendingTickRosterMutation();
        if (state.LastProcessedAt != Now)
        {
            throw new ArgumentException(
                "A newly registered combatant must use the host's current logical instant.",
                nameof(state));
        }

        using (SuppressRuntimeCheckpointPersistence())
        {
            _stateStore.Register(state);
            if (!_spatialSimulation.IsRegistered(state.EntityId))
                _spatialSimulation.Register(new CombatantSpatialState(
                    state.EntityId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
        }
        PersistRuntimeCheckpointIfAllowed();
    }

    /// <summary>
    /// Creates and registers a player, enemy, or boss from its authoritative
    /// definition. Derived statistics and initial resources are composed here.
    /// </summary>
    public void RegisterCombatant(CombatantDefinition definition)
    {
        lock (_identityGate)
        {
            EnsureNoPendingTickRosterMutation();
            ArgumentNullException.ThrowIfNull(definition);
            EnsurePlayerIdentityRoleCompatibility(definition.EntityId, definition.Role);
            _combatantRegistration.Register(definition);
            if (definition.BodyCollisionMap is { } bodyCollisionMap)
                _bodyCollisionMaps[definition.EntityId] = bodyCollisionMap;
            else
                _bodyCollisionMaps.Remove(definition.EntityId);
            using (SuppressRuntimeCheckpointPersistence())
            {
                if (!_actionScheduler.IsRegistered(definition.EntityId))
                    _actionScheduler.RegisterCombatant(definition.EntityId, definition.Role);
                if (!_spatialSimulation.IsRegistered(definition.EntityId))
                    _spatialSimulation.Register(new CombatantSpatialState(
                        definition.EntityId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
            }
            PersistRuntimeCheckpointIfAllowed();
        }
    }

    /// <summary>
    /// Reattaches an authoritative character/content definition to combat state
    /// restored from the save file without resetting its temporal values.
    /// </summary>
    public void AttachRestoredCombatant(CombatantDefinition definition)
    {
        lock (_identityGate)
        {
            ArgumentNullException.ThrowIfNull(definition);
            EnsurePlayerIdentityRoleCompatibility(definition.EntityId, definition.Role);
            if (_pendingTickJournal is not null &&
                (!_actionScheduler.IsRegistered(definition.EntityId) || !_spatialSimulation.IsRegistered(definition.EntityId)))
                throw new InvalidOperationException("A pending tick can only reattach combatants already present in its durable runtime snapshot.");
            _combatantRegistration.AttachRestored(definition);
            if (definition.BodyCollisionMap is { } bodyCollisionMap)
                _bodyCollisionMaps[definition.EntityId] = bodyCollisionMap;
            else
                _bodyCollisionMaps.Remove(definition.EntityId);
            using (SuppressRuntimeCheckpointPersistence())
            {
                if (!_actionScheduler.IsRegistered(definition.EntityId))
                    _actionScheduler.RegisterCombatant(definition.EntityId, definition.Role);
                if (!_spatialSimulation.IsRegistered(definition.EntityId))
                    _spatialSimulation.Register(new CombatantSpatialState(
                        definition.EntityId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
            }
            PersistRuntimeCheckpointIfAllowed();
            if (!_stateStore.GetActiveCombatants().Any(state => state.EntityId == definition.EntityId))
            {
                using (SuppressRuntimeCheckpointPersistence())
                    _actionScheduler.SetCombatantActive(definition.EntityId, isActive: false);
                PersistRuntimeCheckpointIfAllowed();
            }
        }
    }

    /// <summary>
    /// Updates an attached combatant definition and explicitly supplied resource
    /// transition as one revision-checked temporal-state commit.
    /// </summary>
    public Result<long> UpdateCombatantDefinition(
        CombatantDefinition definition,
        CombatantResourceState updatedResources)
    {
        EnsureNoPendingTickRosterMutation();
        return _combatantRegistration.UpdateDefinition(definition, updatedResources);
    }

    /// <summary>
    /// Atomically commits a player's permanent attribute change and matching combat
    /// resource/profile update in the shared save document.
    /// </summary>
    public Result<long> PurchaseAttributePoint(
        PlayerCharacter expectedPlayer,
        PlayerCharacter updatedPlayer,
        SoulWallet expectedWallet,
        CombatantDefinition updatedDefinition,
        CombatantResourceState updatedResources)
    {
        EnsureNoPendingTickRosterMutation();
        return _combatantRegistration.PurchaseAttributePoint(
            expectedPlayer, updatedPlayer, expectedWallet, updatedDefinition, updatedResources);
    }

    /// <summary>Includes explicitly reconfigured player energy pools in the atomic progression commit.</summary>
    public Result<long> PurchaseAttributePoint(
        PlayerCharacter expectedPlayer,
        PlayerCharacter updatedPlayer,
        SoulWallet expectedWallet,
        CombatantDefinition updatedDefinition,
        CombatantResourceState updatedResources,
        PlayerEnergyState expectedEnergyState,
        PlayerEnergyState updatedEnergyState)
    {
        EnsureNoPendingTickRosterMutation();
        return _combatantRegistration.PurchaseAttributePoint(
            expectedPlayer, updatedPlayer, expectedWallet, updatedDefinition, updatedResources,
            expectedEnergyState, updatedEnergyState);
    }

    /// <summary>
    /// Creates a fresh combat context using the latest persisted resources,
    /// impact debt and revision plus the attached authoritative derived profile.
    /// </summary>
    public Result<CombatantImpactContext> CreateImpactContext(EntityId entityId) =>
        _combatantRegistration.CreateImpactContext(entityId);

    /// <summary>
    /// Retains persistent combatant data while including or excluding it from
    /// active encounter temporal processing.
    /// </summary>
    public void SetCombatantActive(EntityId entityId, bool isActive)
    {
        EnsureNoPendingTickRosterMutation();
        _combatantRegistration.SetActive(entityId, isActive, Now);
        if (!isActive)
            _legacyQueuedActions.DiscardForCombatant(entityId, _actionScheduler);
        if (!isActive)
            _playerActionAdmission.DiscardForCombatant(entityId);
        if (_actionScheduler.IsRegistered(entityId))
            _actionScheduler.SetCombatantActive(entityId, isActive);
    }

    /// <summary>
    /// Low-level impact path for tests and callers that already own hit validation.
    /// Advances logical time, resolves the supplied batch in deterministic order,
    /// refreshes each request from authoritative participant state, then performs
    /// one temporal pass. Gameplay attacks should use AdvanceAndProcessScheduled
    /// so authored action hitbox windows are enforced.
    /// </summary>
    public Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>> AdvanceAndProcess(
        SimulationDuration elapsed,
        IReadOnlyList<CombatImpactResolutionRequest> impactRequests) =>
        AdvanceAndProcessCore(elapsed, impactRequests, scheduledActionInstanceIds: null, defenderBlockIntents: null, geometryRequests: null, weaponGeometryRequests: null);

    /// <summary>
    /// Resolves impacts associated with an active offensive action whose authored
    /// hitbox window contains the resulting logical tick. An optional defender Block
    /// intent is evaluated against the defender's active Block action at that same tick.
    /// Contact geometry remains an upstream responsibility.
    /// </summary>
    public Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>> AdvanceAndProcessScheduled(
        SimulationDuration elapsed,
        IReadOnlyList<ScheduledCombatImpactRequest> scheduledImpactRequests)
    {
        ArgumentNullException.ThrowIfNull(scheduledImpactRequests);
        var scheduled = scheduledImpactRequests.ToArray();
        if (scheduled.Any(request => request is null))
        {
            return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                new GameError("combat.runtime.null_scheduled_impact", "A scheduled impact batch cannot contain null requests."));
        }

        return AdvanceAndProcessCore(
            elapsed,
            scheduled.Select(request => request.ImpactRequest).ToArray(),
            scheduled.Select(request => request.ActionInstanceId).ToArray(),
            scheduled.Select(request => request.DefenderBlockIntent).ToArray(),
            geometryRequests: null,
            weaponGeometryRequests: null);
    }

    /// <summary>
    /// Resolves impacts only when explicitly authored attack and body profiles
    /// intersect at the resulting authoritative simulation tick. Geometry is
    /// evaluated after movement and action advancement, immediately before impact resolution.
    /// </summary>
    public Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>> AdvanceAndProcessGeometryScheduled(
        SimulationDuration elapsed,
        IReadOnlyList<ScheduledCombatGeometryImpactRequest> geometryImpactRequests)
    {
        ArgumentNullException.ThrowIfNull(geometryImpactRequests);
        var scheduled = geometryImpactRequests.ToArray();
        if (scheduled.Any(request => request is null))
        {
            return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                new GameError("combat.runtime.null_geometry_impact", "A geometry impact batch cannot contain null requests."));
        }

        return AdvanceAndProcessCore(
            elapsed,
            scheduled.Select(request => request.ImpactRequest).ToArray(),
            scheduled.Select(request => request.ActionInstanceId).ToArray(),
            scheduled.Select(request => request.DefenderBlockIntent).ToArray(),
            scheduled,
            weaponGeometryRequests: null);
    }

    /// <summary>
    /// Resolves an impact using an exact-tick authored weapon pose track.
    /// The pose is looked up after the runtime advances its clock, spatial state,
    /// and action scheduler; missing samples fail closed without interpolating.
    /// </summary>
    public Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>> AdvanceAndProcessWeaponGeometryScheduled(
        SimulationDuration elapsed,
        IReadOnlyList<ScheduledCombatWeaponImpactRequest> weaponImpactRequests)
    {
        ArgumentNullException.ThrowIfNull(weaponImpactRequests);
        var scheduled = weaponImpactRequests.ToArray();
        if (scheduled.Any(request => request is null))
        {
            return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                new GameError("combat.runtime.null_weapon_geometry_impact", "A weapon geometry impact batch cannot contain null requests."));
        }

        return AdvanceAndProcessCore(
            elapsed,
            scheduled.Select(request => request.ImpactRequest).ToArray(),
            scheduled.Select(request => request.ActionInstanceId).ToArray(),
            scheduled.Select(request => request.DefenderBlockIntent).ToArray(),
            geometryRequests: null,
            weaponGeometryRequests: scheduled);
    }

    /// <summary>
    /// Detects weapon-to-weapon contacts for the current logical tick after the
    /// normal runtime advance. This is evidence-only: it does not invent clash
    /// consequences or alter either action's execution state.
    /// </summary>
    public Result<IReadOnlyList<CombatWeaponClashContact>> DetectWeaponClashesAtCurrentInstant(
        IReadOnlyList<ScheduledCombatWeaponClashRequest> clashRequests)
    {
        ArgumentNullException.ThrowIfNull(clashRequests);
        var contacts = new List<CombatWeaponClashContact>();
        foreach (var request in clashRequests)
        {
            if (request is null)
                return Result<IReadOnlyList<CombatWeaponClashContact>>.Failure(
                    new GameError("combat.runtime.null_weapon_clash_request", "A weapon clash batch cannot contain null requests."));

            if (!_actionScheduler.IsRegistered(request.FirstCombatantId) ||
                !_actionScheduler.IsRegistered(request.SecondCombatantId))
                return Result<IReadOnlyList<CombatWeaponClashContact>>.Failure(
                    new GameError("combat.runtime.weapon_clash_combatant_not_registered", "Both weapon owners must be registered with the action scheduler."));

            var firstAction = _actionScheduler.GetActiveActions(request.FirstCombatantId)
                .FirstOrDefault(action => action.ActionInstanceId == request.FirstActionInstanceId);
            var secondAction = _actionScheduler.GetActiveActions(request.SecondCombatantId)
                .FirstOrDefault(action => action.ActionInstanceId == request.SecondActionInstanceId);
            if (firstAction is null || secondAction is null)
                return Result<IReadOnlyList<CombatWeaponClashContact>>.Failure(
                    new GameError("combat.runtime.weapon_clash_action_not_active", "Both weapon clash actions must be active at the current logical instant."));

            if (!firstAction.Execution.IsHitboxActive || !secondAction.Execution.IsHitboxActive ||
                firstAction.Kind is not (CombatScheduledActionKind.Offensive or CombatScheduledActionKind.CombatArt) ||
                secondAction.Kind is not (CombatScheduledActionKind.Offensive or CombatScheduledActionKind.CombatArt))
                continue;

            if (request.FirstPoseTrack.ActionId != firstAction.Execution.Definition.ActionId ||
                request.SecondPoseTrack.ActionId != secondAction.Execution.Definition.ActionId)
                return Result<IReadOnlyList<CombatWeaponClashContact>>.Failure(
                    new GameError("combat.runtime.weapon_clash_pose_track_identity_mismatch", "Each exact pose track must belong to its scheduled weapon action."));

            var firstElapsed = firstAction.Execution.ElapsedTicks;
            var secondElapsed = secondAction.Execution.ElapsedTicks;
            if (firstElapsed <= 0 || secondElapsed <= 0 ||
                !request.FirstPoseTrack.TryGetPose(firstElapsed - 1, out var previousFirstPose) || previousFirstPose is null ||
                !request.FirstPoseTrack.TryGetPose(firstElapsed, out var currentFirstPose) || currentFirstPose is null ||
                !request.SecondPoseTrack.TryGetPose(secondElapsed - 1, out var previousSecondPose) || previousSecondPose is null ||
                !request.SecondPoseTrack.TryGetPose(secondElapsed, out var currentSecondPose) || currentSecondPose is null)
                return Result<IReadOnlyList<CombatWeaponClashContact>>.Failure(
                    new GameError("combat.runtime.weapon_clash_pose_not_authored_for_tick", "Exact authored poses for both weapons must exist at both ends of the current logical tick."));

            contacts.AddRange(CombatWeaponToWeaponContactDetector.FindSweptContacts(
                request.FirstWeaponProfile, previousFirstPose, currentFirstPose,
                _spatialSimulation.GetPreviousState(request.FirstCombatantId),
                _spatialSimulation.GetState(request.FirstCombatantId),
                request.SecondWeaponProfile, previousSecondPose, currentSecondPose,
                _spatialSimulation.GetPreviousState(request.SecondCombatantId),
                _spatialSimulation.GetState(request.SecondCombatantId),
                _ticksPerSecond));
        }

        return Result<IReadOnlyList<CombatWeaponClashContact>>.Success(Array.AsReadOnly(contacts.ToArray()));
    }
    /// <summary>
    /// Resolves the canonical weapon-clash evidence for each action pair at the
    /// current logical instant. Outcomes are descriptive contact state only:
    /// this method never applies damage, actor displacement, or action cancellation.
    /// </summary>
    public Result<IReadOnlyList<CombatWeaponClashResolution>> ResolveWeaponClashesAtCurrentInstant(
        IReadOnlyList<ScheduledCombatWeaponClashRequest> clashRequests)
    {
        ArgumentNullException.ThrowIfNull(clashRequests);
        var supplied = clashRequests.ToArray();
        if (supplied.Any(request => request is null))
            return Result<IReadOnlyList<CombatWeaponClashResolution>>.Failure(
                new GameError("combat.runtime.null_weapon_clash_request", "A weapon clash batch cannot contain null requests."));

        var ordered = supplied
            .OrderBy(request => request.FirstCombatantId.ToString(), StringComparer.Ordinal)
            .ThenBy(request => request.SecondCombatantId.ToString(), StringComparer.Ordinal)
            .ThenBy(request => request.FirstActionInstanceId)
            .ThenBy(request => request.SecondActionInstanceId)
            .ToArray();
        var seenPairs = new HashSet<(string FirstCombatant, string SecondCombatant, long FirstAction, long SecondAction)>();
        var resolutions = new List<CombatWeaponClashResolution>();

        foreach (var request in ordered)
        {
            var firstId = request.FirstCombatantId.ToString();
            var secondId = request.SecondCombatantId.ToString();
            var reversed = string.CompareOrdinal(firstId, secondId) > 0;
            var pair = reversed
                ? (secondId, firstId, request.SecondActionInstanceId, request.FirstActionInstanceId)
                : (firstId, secondId, request.FirstActionInstanceId, request.SecondActionInstanceId);
            if (!seenPairs.Add(pair))
                continue;

            var detected = DetectWeaponClashesAtCurrentInstant([request]);
            if (detected.IsFailure)
                return Result<IReadOnlyList<CombatWeaponClashResolution>>.Failure(detected.Error!);

            resolutions.AddRange(CombatWeaponClashResolver.Resolve(
                detected.Value,
                request.FirstAllowsBindContinuation && request.SecondAllowsBindContinuation));
        }

        var canonical = resolutions
            .OrderBy(result => result.Contact.TimeFraction)
            .ThenBy(result => result.Contact.FirstWeaponPartId, StringComparer.Ordinal)
            .ThenBy(result => result.Contact.SecondWeaponPartId, StringComparer.Ordinal)
            .ToArray();
        return Result<IReadOnlyList<CombatWeaponClashResolution>>.Success(Array.AsReadOnly(canonical));
    }

    private Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>> AdvanceAndProcessCore(
        SimulationDuration elapsed,
        IReadOnlyList<CombatImpactResolutionRequest> impactRequests,
        IReadOnlyList<long>? scheduledActionInstanceIds,
        IReadOnlyList<CombatBlockInputIntent?>? defenderBlockIntents,
        IReadOnlyList<ScheduledCombatGeometryImpactRequest>? geometryRequests,
        IReadOnlyList<ScheduledCombatWeaponImpactRequest>? weaponGeometryRequests)
    {
        if (elapsed.Ticks <= 0)
        {
            return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                new GameError("combat.runtime.invalid_step_duration", "A combat simulation step must advance at least one logical tick."));
        }

        if (_stepCoordinator.HasPendingTemporalPhase)
        {
            return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                new GameError(
                    "combat.runtime.temporal_phase_pending",
                    "Retry the pending temporal phase before advancing the combat clock."));
        }

        ArgumentNullException.ThrowIfNull(impactRequests);

        if (!_saveLifecycle.IsCombatInProgress)
            _saveLifecycle.BeginCombat();

        var activeIds = _stateStore.GetActiveCombatants()
            .Select(state => state.EntityId)
            .ToHashSet();
        var requests = impactRequests.ToArray();

        foreach (var request in requests)
        {
            if (request is null)
            {
                return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                    new GameError("combat.runtime.null_impact_request", "An impact batch cannot contain null requests."));
            }

            if (!activeIds.Contains(request.Attacker.EntityId) || !activeIds.Contains(request.Defender.EntityId))
            {
                return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                    new GameError(
                        "combat.runtime.inactive_impact_participant",
                        "Both attacker and defender must be registered and active before an impact can be resolved."));
            }
        }

        var nextInstant = _clock.Now.Add(elapsed);
        var requestFingerprints = requests.Select(request => request.ContentFingerprint).ToArray();
        var tickInputFingerprint = ComputeTickInputFingerprint(
            requests, scheduledActionInstanceIds, defenderBlockIntents, geometryRequests, weaponGeometryRequests);
        if (_pendingTickJournal is null)
        {
            var tickId = CreateDeterministicTickId(nextInstant.Tick, elapsed.Ticks);
            var impactIds = requests.Select((request, ordinal) =>
                CreateDeterministicImpactId(tickId, ordinal)).ToArray();
            _pendingTickJournal = new PendingCombatTickJournal(
                tickId,
                nextInstant.Tick,
                elapsed.Ticks,
                CombatTickJournalPhase.ImpactPending,
                impactIds,
                requestFingerprints,
                tickInputFingerprint);
            // Durable intent precedes movement, action advancement and impact application.
            PersistRuntimeCheckpointIfAllowed();
        }
        else if (_pendingTickJournal.Phase != CombatTickJournalPhase.ImpactPending ||
                 _pendingTickJournal.Tick != nextInstant.Tick ||
                 _pendingTickJournal.DurationTicks != elapsed.Ticks ||
                 !_pendingTickJournal.RequestFingerprints.SequenceEqual(requestFingerprints, StringComparer.Ordinal) ||
                 !string.Equals(_pendingTickJournal.TickInputFingerprint, tickInputFingerprint, StringComparison.Ordinal))
        {
            return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                new GameError("combat.runtime.pending_tick_intent_mismatch",
                    "A pending tick must be resumed with the same logical instant, duration and ordered impact intents."));
        }

        if (_pendingTickJournal.ImpactIds.Count != requests.Length)
            return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                new GameError("combat.runtime.pending_tick_impact_count_mismatch",
                    "The resumed tick does not contain the same number of impact intents."));

        requests = requests.Select((request, ordinal) =>
            request.WithImpactId(_pendingTickJournal.ImpactIds[ordinal])).ToArray();
        _pendingCheckpointInstant = nextInstant;
        using var checkpointSuppression = SuppressRuntimeCheckpointPersistence();
        var previousTick = _clock.Now.Tick;
        _clock.Advance(elapsed);
        for (var tick = previousTick + 1; tick <= _clock.Now.Tick; tick++)
        {
            _spatialSimulation.AdvanceOneTick(tick, _actionScheduler.GetAllActiveActions());
            _actionScheduler.AdvanceTo(tick);
            _legacyQueuedActions.ProcessAtCurrentInstant(_actionScheduler);
            _playerActionAdmission.ProcessAtCurrentInstant();
        }

        var activeActionIds = _actionScheduler.GetAllActiveActions()
            .Select(action => action.ActionInstanceId)
            .ToHashSet();
        _weaponImpactLedger.RemoveInactiveActions(activeActionIds);
        _contactRearmTracker.RemoveInactiveActions(activeActionIds);

        Func<Result<IReadOnlyList<CombatImpactResolutionResult>>> resolveImpactBatch = () =>
        {
            var resolved = new List<CombatImpactResolutionResult>(requests.Length);
            for (var index = 0; index < requests.Length; index++)
            {
                var request = requests[index];
                long? weaponActionInstanceId = null;
                IReadOnlyList<CombatImpactContact>? detectedWeaponContacts = null;
                decimal? weaponExecutionMultiplier = null;
                IReadOnlyList<CombatContactPair>? weaponContactPairs = null;
                IReadOnlyList<CombatNamedBodySeparation>? weaponContactSeparations = null;
                if (scheduledActionInstanceIds is not null)
                {
                    if (!_actionScheduler.IsRegistered(request.Attacker.EntityId) ||
                        _actionScheduler.GetCombatantRole(request.Attacker.EntityId) != request.Attacker.Role)
                    {
                        return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                            new GameError(
                                "combat.runtime.scheduled_attacker_not_registered",
                                "The scheduled attack owner must be registered with the same authoritative combatant role."));
                    }

                    var action = _actionScheduler.GetActiveActions(request.Attacker.EntityId)
                        .FirstOrDefault(candidate => candidate.ActionInstanceId == scheduledActionInstanceIds[index]);
                    if (action is null)
                    {
                        return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                            new GameError(
                                "combat.runtime.scheduled_action_not_active",
                                "The impact does not reference an action currently executing for its attacker."));
                    }

                    var categoryMatches = action.Kind switch
                    {
                        CombatScheduledActionKind.Offensive when request.Attacker.Role == CombatantRole.Player =>
                            request.ActionCategory == CombatActionCategory.PlayerNormalAttack,
                        CombatScheduledActionKind.Offensive when request.Attacker.Role == CombatantRole.Enemy =>
                            request.ActionCategory == CombatActionCategory.EnemyAttack,
                        CombatScheduledActionKind.CombatArt when request.Attacker.Role == CombatantRole.Player =>
                            request.ActionCategory == CombatActionCategory.PlayerCombatArt,
                        _ => false
                    };

                    if (!categoryMatches)
                    {
                        return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                            new GameError(
                                "combat.runtime.scheduled_action_category_mismatch",
                                "The scheduled action kind and impact action category do not match."));
                    }

                    if (!action.Execution.IsHitboxActive)
                    {
                        return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                            new GameError(
                                "combat.runtime.impact_outside_active_window",
                                "An impact can resolve only while its scheduled action has an active hitbox window."));
                    }

                    if (geometryRequests is not null)
                    {
                        var geometryRequest = geometryRequests[index];
                        if (geometryRequest.ActionInstanceId != action.ActionInstanceId ||
                            geometryRequest.ImpactRequest.Attacker.EntityId != action.CombatantId)
                        {
                            return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                new GameError(
                                    "combat.runtime.geometry_candidate_identity_mismatch",
                                    "The geometry request must reference the exact scheduled action and attacker."));
                        }

                        var contacts = CombatGeometryContactDetector.FindContacts(
                            action,
                            geometryRequest.AttackerProfile,
                            _spatialSimulation.GetState(request.Attacker.EntityId),
                            geometryRequest.DefenderProfile,
                            _spatialSimulation.GetState(request.Defender.EntityId));
                        if (contacts.Count == 0)
                        {
                            return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                new GameError(
                                    "combat.runtime.no_geometric_contact",
                                    "The authored attack and defender profiles do not intersect at the impact tick."));
                        }
                    }

                    if (weaponGeometryRequests is not null)
                    {
                        var weaponRequest = weaponGeometryRequests[index];
                        if (weaponRequest.ActionInstanceId != action.ActionInstanceId ||
                            weaponRequest.ImpactRequest.Attacker.EntityId != action.CombatantId ||
                            weaponRequest.PoseTrack.ActionId != action.Execution.Definition.ActionId)
                        {
                            return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                new GameError(
                                    "combat.runtime.weapon_pose_track_identity_mismatch",
                                    "The weapon request, pose track, and scheduled action must share the same attacker and action identity."));
                        }

                        var expectedExecutionKind = request.AttackResponseDefinition.AttackClass switch
                        {
                            CombatAttackClass.Slash => CombatWeaponExecutionKind.Cut,
                            CombatAttackClass.Thrust => CombatWeaponExecutionKind.Thrust,
                            _ => (CombatWeaponExecutionKind?)null
                        };
                        if (expectedExecutionKind is { } requiredKind)
                        {
                            if (weaponRequest.ExecutionQuality is null)
                            {
                                return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                    new GameError(
                                        "combat.runtime.weapon_execution_quality_missing",
                                        "Slash and thrust impacts require authored orientation and measured relative-speed validation."));
                            }
                            if (!weaponRequest.ExecutionQuality.IsValid ||
                                weaponRequest.ExecutionQuality.Kind != requiredKind)
                            {
                                var code = weaponRequest.ExecutionQuality.FailureCode ??
                                           "combat.runtime.weapon_execution_quality_invalid";
                                return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                    new GameError(code,
                                        "The measured weapon execution does not satisfy the required cut or thrust constraints."));
                            }
                            weaponExecutionMultiplier = weaponRequest.ExecutionQuality.DamageMultiplier;
                        }
                        else if (weaponRequest.ExecutionQuality is { } suppliedQuality)
                        {
                            if (!suppliedQuality.IsValid)
                            {
                                return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                    new GameError(
                                        suppliedQuality.FailureCode ?? "combat.runtime.weapon_execution_quality_invalid",
                                        "The supplied weapon execution quality is invalid."));
                            }
                            weaponExecutionMultiplier = suppliedQuality.DamageMultiplier;
                        }

                        if (_weaponImpactLedger.HasResolvedImpact(
                            action.ActionInstanceId, request.Defender.EntityId))
                        {
                            return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                new GameError(
                                    "combat.runtime.weapon_target_already_hit",
                                    "A weapon action may resolve only one impact against each target."));
                        }

                        weaponActionInstanceId = action.ActionInstanceId;

                        var previousElapsedTick = action.Execution.ElapsedTicks - 1;
                        if (previousElapsedTick < 0 ||
                            !weaponRequest.PoseTrack.TryGetPose(previousElapsedTick, out var previousWeaponPose) ||
                            previousWeaponPose is null ||
                            !weaponRequest.PoseTrack.TryGetPose(action.Execution.ElapsedTicks, out var weaponPose) ||
                            weaponPose is null)
                        {
                            return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                new GameError(
                                    "combat.runtime.weapon_pose_not_authored_for_tick",
                                    "Exact authored weapon poses must exist for both ends of the current logical tick."));
                        }

                        var previousAttackerState = _spatialSimulation.GetPreviousState(request.Attacker.EntityId);
                        var currentAttackerState = _spatialSimulation.GetState(request.Attacker.EntityId);
                        var previousDefenderState = _spatialSimulation.GetPreviousState(request.Defender.EntityId);
                        var currentDefenderState = _spatialSimulation.GetState(request.Defender.EntityId);

                        var defenderBodyMap = weaponRequest.DefenderBodyMap;
                        if (defenderBodyMap is null)
                            _bodyCollisionMaps.TryGetValue(request.Defender.EntityId, out defenderBodyMap);
                        if (defenderBodyMap is not null)
                        {
                            var previousSeparations = CombatNamedBodyContactDetector.FindCurrentSeparations(
                                action, weaponRequest.WeaponProfile, previousWeaponPose,
                                previousAttackerState, defenderBodyMap, previousDefenderState);
                            foreach (var separation in previousSeparations.Where(item =>
                                         item.SeparationDistanceMeters >= CombatContactRearmTracker.RequiredSeparationMeters))
                            {
                                _contactRearmTracker.ObserveSeparation(
                                    new CombatContactPair(action.ActionInstanceId, request.Attacker.EntityId,
                                        request.Defender.EntityId, separation.WeaponPartId, separation.DefenderZoneId),
                                    separation.SeparationDistanceMeters);
                            }

                            var namedContacts = CombatNamedBodyContactDetector.FindSweptContacts(
                                action,
                                weaponRequest.WeaponProfile,
                                previousWeaponPose,
                                weaponPose,
                                previousAttackerState,
                                currentAttackerState,
                                defenderBodyMap,
                                previousDefenderState,
                                currentDefenderState,
                                _ticksPerSecond);
                            weaponContactSeparations = CombatNamedBodyContactDetector.FindCurrentSeparations(
                                action, weaponRequest.WeaponProfile, weaponPose,
                                currentAttackerState, defenderBodyMap, currentDefenderState);

                            if (namedContacts.Count == 0)
                            {
                                foreach (var separation in weaponContactSeparations.Where(item =>
                                             item.SeparationDistanceMeters >= CombatContactRearmTracker.RequiredSeparationMeters))
                                {
                                    _contactRearmTracker.ObserveSeparation(
                                        new CombatContactPair(action.ActionInstanceId, request.Attacker.EntityId,
                                            request.Defender.EntityId, separation.WeaponPartId, separation.DefenderZoneId),
                                        separation.SeparationDistanceMeters);
                                }
                                return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                    new GameError(
                                        "combat.runtime.no_weapon_named_body_contact",
                                        "No weapon component intersects an authored defender body zone during the current tick."));
                            }

                            weaponContactPairs = namedContacts.Select(contact => new CombatContactPair(
                                action.ActionInstanceId, contact.AttackerId, contact.DefenderId,
                                contact.WeaponPartId, contact.DefenderZoneId)).ToArray();
                            if (weaponContactPairs.Any(pair => !_contactRearmTracker.IsArmed(pair)))
                            {
                                return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                    new GameError(
                                        "combat.runtime.weapon_contact_not_rearmed",
                                        "A persistent weapon/body contact must separate by at least 0.08 m before it can begin another contact."));
                            }

                            detectedWeaponContacts = namedContacts.Select(contact => new CombatImpactContact(
                                contact.WeaponPartId,
                                contact.DefenderZoneId,
                                contact.Manifold.Point,
                                contact.Manifold.Normal,
                                contact.Manifold.PenetrationDepth,
                                contact.Kinematics?.RelativeVelocity,
                                contact.Kinematics?.ClosingSpeedMetersPerSecond,
                                contact.TimeFraction)).ToArray();
                        }
                        else
                        {
                            var contacts = CombatWeaponGeometryContactDetector.FindSweptContacts(
                                action,
                                weaponRequest.WeaponProfile,
                                previousWeaponPose,
                                weaponPose,
                                previousAttackerState,
                                currentAttackerState,
                                weaponRequest.DefenderProfile,
                                previousDefenderState,
                                currentDefenderState);
                            if (contacts.Count == 0)
                            {
                                return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(
                                    new GameError(
                                        "combat.runtime.no_weapon_geometric_contact",
                                        "No authored weapon component intersects the defender at the impact tick."));
                            }
                        }
                    }
                }

                var currentRequest = request.WithCombatants(
                    RefreshContext(request.Attacker),
                    RefreshContext(request.Defender));
                if (detectedWeaponContacts is not null)
                    currentRequest = currentRequest.WithContacts(detectedWeaponContacts);
                if (weaponExecutionMultiplier is { } qualityMultiplier)
                    currentRequest = currentRequest.WithExecutionQualityMultiplier(qualityMultiplier);

                if (defenderBlockIntents is not null &&
                    defenderBlockIntents[index] is { } blockIntent)
                {
                    var blockIsActiveAtImpact =
                        _actionScheduler.IsRegistered(request.Defender.EntityId) &&
                        _actionScheduler.GetActiveActions(request.Defender.EntityId).Any(candidate =>
                            candidate.Kind == CombatScheduledActionKind.Block &&
                            candidate.Execution.Phase == CombatActionPhase.Active);

                    var defenseResponse = _defenseResponseResolver.ResolveAtImpact(
                        blockIntent,
                        blockIsActiveAtImpact,
                        currentRequest.AttackResponseDefinition,
                        currentRequest.Defender.HasShield);

                    currentRequest = currentRequest.WithDefenseResponse(
                        defenseResponse,
                        blockIntent.WasActivatedInsidePerfectWindow);
                }

                var result = _impactResolver.Resolve(currentRequest);
                if (result.IsFailure)
                    return Result<IReadOnlyList<CombatImpactResolutionResult>>.Failure(result.Error!);

                if (weaponActionInstanceId is { } resolvedWeaponActionId)
                    _weaponImpactLedger.RecordImpact(resolvedWeaponActionId, request.Defender.EntityId);

                if (weaponContactPairs is not null)
                {
                    foreach (var pair in weaponContactPairs)
                        _contactRearmTracker.TryBeginContact(pair);
                    if (weaponContactSeparations is not null)
                    {
                        foreach (var separation in weaponContactSeparations.Where(item =>
                                     item.SeparationDistanceMeters >= CombatContactRearmTracker.RequiredSeparationMeters))
                        {
                            _contactRearmTracker.ObserveSeparation(
                                new CombatContactPair(
                                    weaponContactPairs[0].ActionInstanceId,
                                    request.Attacker.EntityId,
                                    request.Defender.EntityId,
                                    separation.WeaponPartId,
                                    separation.DefenderZoneId),
                                separation.SeparationDistanceMeters);
                        }
                    }
                }

                resolved.Add(result.Value);
            }

            return Result<IReadOnlyList<CombatImpactResolutionResult>>.Success(resolved.AsReadOnly());
        };

        var stepResult = _stepCoordinator.ProcessCurrentInstant(
            resolveImpactBatch,
            _ => PersistTemporalPendingCheckpoint(nextInstant));
        if (stepResult.IsSuccess)
        {
            _pendingImpactRetry = null;
            if (stepResult.Value.TemporalProcessing.RevisionConflicts.Count == 0)
            {
                _pendingTickJournal = null;
                PersistRuntimeCheckpoint(nextInstant);
                _pendingCheckpointInstant = null;
            }
        }
        else if (!_stepCoordinator.HasPendingTemporalPhase)
        {
            _pendingImpactRetry = resolveImpactBatch;
        }

        return stepResult;
    }

    /// <summary>
    /// Retries only Posture recovery and Impact Debt decay after a revision conflict.
    /// It never resolves or republishes the previous impact batch.
    /// </summary>
    public Result<CombatTemporalProcessingSummary> RetryTemporalPhase()
    {
        if (_pendingImpactRetry is not null)
        {
            var retriedImpact = RetryPendingImpactPhase();
            if (retriedImpact.IsFailure)
                return Result<CombatTemporalProcessingSummary>.Failure(retriedImpact.Error!);
            return Result<CombatTemporalProcessingSummary>.Success(retriedImpact.Value.TemporalProcessing);
        }

        var temporal = _stepCoordinator.RetryTemporalPhase();
        if (temporal.IsSuccess && temporal.Value.RevisionConflicts.Count == 0)
        {
            var checkpoint = _pendingCheckpointInstant ?? new SimulationInstant(_pendingTickJournal?.Tick ?? _clock.Now.Tick);
            _pendingTickJournal = null;
            PersistRuntimeCheckpoint(checkpoint);
            _pendingCheckpointInstant = null;
        }
        return temporal;
    }

    /// <summary>Retries the exact failed impact batch at the already-advanced logical instant.</summary>
    public Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>> RetryPendingImpactPhase()
    {
        if (_pendingImpactRetry is null)
            return Result<CombatSimulationStepResult<IReadOnlyList<CombatImpactResolutionResult>>>.Failure(
                new GameError("combat.runtime.no_pending_impact_phase", "There is no failed impact batch to retry."));

        var retry = _pendingImpactRetry;
        var result = _stepCoordinator.ProcessCurrentInstant(
            retry,
            _ => PersistTemporalPendingCheckpoint(_pendingCheckpointInstant ?? _clock.Now));
        if (result.IsFailure)
            return result;

        _pendingImpactRetry = null;
        if (result.Value.TemporalProcessing.RevisionConflicts.Count == 0)
        {
            var checkpoint = _pendingCheckpointInstant ?? _clock.Now;
            _pendingTickJournal = null;
            PersistRuntimeCheckpoint(checkpoint);
            _pendingCheckpointInstant = null;
        }
        return result;
    }

    /// <summary>
    /// Disposes the session without completing an active encounter. Any uncommitted
    /// combat mutations are discarded and the previous safe snapshot remains authoritative.
    /// </summary>
    public void Dispose()
    {
        if (_saveLifecycle is IDisposable disposable)
            disposable.Dispose();
    }

    private CombatantImpactContext RefreshContext(CombatantImpactContext context)
    {
        if (!_stateStore.TryGet(context.EntityId, out var state) || state is null)
            throw new InvalidOperationException(
                $"Combatant '{context.EntityId}' disappeared before its impact could be resolved.");

        return context.WithTemporalState(
            state.Resources,
            state.ImpactDebt,
            state.DebtCapacity,
            state.DebtDecayTimeSeconds,
            state.Revision);
    }

    private sealed class SoulWalletReadOnlyView(ISoulWalletRepository inner) : MythicalExodus.Application.Economy.ISoulWalletReader
    {
        public SoulWallet? LoadWallet(EntityId playerId) => inner.LoadWallet(playerId);
        public IReadOnlyList<SoulWallet> LoadAllWallets() => inner.LoadAllWallets();
    }

    private sealed class PlayerEnergyReadOnlyView(IPlayerEnergyStateRepository inner) : IPlayerEnergyStateReader
    {
        public PlayerEnergyState? LoadEnergyState(EntityId playerId) => inner.LoadEnergyState(playerId);
        public IReadOnlyList<PlayerEnergyState> LoadAllEnergyStates() => inner.LoadAllEnergyStates();
    }

    private sealed class RoleAwarePlayerCharacterRepository(
        IPlayerCharacterRepository inner,
        ICombatTemporalStateStore combatStateStore,
        CombatantRegistrationService combatantRegistration,
        bool enforceAtomicProfileWrites,
        object identityGate) : IPlayerCharacterRepository
    {
        public void Save(PlayerCharacter character)
        {
            ArgumentNullException.ThrowIfNull(character);
            lock (identityGate)
            {
                if (!enforceAtomicProfileWrites)
                {
                    if (combatStateStore.TryGet(character.Id, out _))
                    {
                        if (!combatantRegistration.IsPlayerDefinitionAttached(character.Id))
                            throw new InvalidOperationException(
                                $"Player character '{character.Id}' cannot claim an identity already registered by a combatant without an attached Player definition.");
                        if (!combatantRegistration.IsPlayerDefinitionCompatible(character))
                            throw new InvalidOperationException(
                                $"Player character '{character.Id}' cannot change attributes while its combat definition is attached; use the atomic progression transaction.");
                    }
                    inner.Save(character);
                    return;
                }

                if (combatStateStore.TryGet(character.Id, out _))
                {
                    if (!combatantRegistration.IsPlayerDefinitionAttached(character.Id))
                        throw new InvalidOperationException(
                            $"Player character '{character.Id}' cannot claim an identity already registered by a combatant without an attached Player definition.");
                    if (!combatantRegistration.IsPlayerDefinitionCompatible(character))
                        throw new InvalidOperationException(
                            $"Player character '{character.Id}' cannot change attributes while its combat definition is attached; use the atomic progression transaction.");
                }

                var persisted = inner.Load(character.Id);
                if (persisted is null)
                {
                    var baseline = PlayerClassDefaults.GetInitialAttributes(character.Class);
                    if (character.Level != 1 ||
                        character.InitialAttributes != baseline ||
                        character.Attributes != baseline)
                        throw new InvalidOperationException(
                            "A new character repository write must use the approved level-one class baseline; use PlayerCharacterCreationService for an atomic player aggregate.");
                    inner.Save(character);
                    return;
                }

                if (persisted.Class != character.Class ||
                    persisted.InitialAttributes != character.InitialAttributes ||
                    persisted.Attributes != character.Attributes ||
                    persisted.IsActive != character.IsActive)
                    throw new InvalidOperationException(
                        $"Player character '{character.Id}' cannot change its persisted profile through the repository; use the atomic progression transaction.");
            }
        }

        public PlayerCharacter? Load(EntityId entityId) => inner.Load(entityId);

        public IReadOnlyList<PlayerCharacter> LoadAll() => inner.LoadAll();

        public bool Delete(EntityId entityId)
        {
            lock (identityGate)
            {
                if (combatStateStore.TryGet(entityId, out _))
                    return false;
                return inner.Delete(entityId);
            }
        }
    }

    private sealed class HeadlessMuertebenditaEligibilitySink : IMuertebenditaEligibilitySink
    {
        private readonly Dictionary<EntityId, bool> _eligibility = [];

        public void SetEligible(EntityId entityId, bool isEligible) =>
            _eligibility[entityId] = isEligible;

        public bool IsEligible(EntityId entityId) =>
            _eligibility.TryGetValue(entityId, out var eligible) && eligible;
    }

    private sealed class HeadlessCombatImpactEventSink :
        ICombatImpactEventSink,
        ICombatImpactEventAcknowledgementSink
    {
        private const int PublishedHistoryCapacity = 256;
        private readonly Queue<CombatImpactResolutionResult> _published = [];
        private readonly HashSet<Guid> _unacknowledgedImpactIds = [];

        public void Publish(Guid impactId, CombatImpactResolutionResult impact)
        {
            // The outbox stops at the first failed delivery, so an unacknowledged
            // impact is the only event that can be retried before later entries.
            if (!_unacknowledgedImpactIds.Add(impactId))
                return;

            if (_published.Count == PublishedHistoryCapacity)
                _published.Dequeue();

            _published.Enqueue(impact);
        }

        public void Acknowledge(Guid impactId) =>
            _unacknowledgedImpactIds.Remove(impactId);

        public IReadOnlyList<CombatImpactResolutionResult> Snapshot() =>
            Array.AsReadOnly(_published.ToArray());
    }
}
