using MythicalExodus.Application.Calculations;
using MythicalExodus.Application.Characters;
using MythicalExodus.Application.Economy;
using MythicalExodus.Application.Resources;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Time;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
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
public sealed class HeadlessCombatRuntime
{
    private readonly ManualGameClock _clock;
    private readonly decimal _ticksPerSecond;
    private readonly CombatEncounterActionScheduler _actionScheduler;
    private readonly CombatActionInputRouter _actionInputs;
    private readonly CombatSpatialSimulation _spatialSimulation;
    private readonly CombatWeaponImpactLedger _weaponImpactLedger = new();
    private readonly CombatContactRearmTracker _contactRearmTracker = new();
    private readonly Dictionary<EntityId, CombatBodyCollisionMap> _bodyCollisionMaps = [];
    private readonly ICombatTemporalStateStore _stateStore;
    private readonly IPlayerCharacterRepository _playerCharacters;
    private readonly ISoulWalletRepository _soulWallets;
    private readonly IPlayerEnergyStateRepository _playerEnergies;
    private readonly PlayerEnergyStateService _playerEnergyService;
    private readonly CombatantRegistrationService _combatantRegistration;
    private readonly CombatImpactResolutionCoordinator _impactResolver;
    private readonly CombatDefenseResponseResolver _defenseResponseResolver = new();
    private readonly CombatSimulationStepCoordinator _stepCoordinator;
    private readonly HeadlessMuertebenditaEligibilitySink _eligibilitySink;
    private readonly HeadlessCombatImpactEventSink _eventSink;

    /// <summary>Opens a legacy JSON save file without changing its storage format.</summary>
    public HeadlessCombatRuntime(string saveFilePath, decimal ticksPerSecond)
        : this(new JsonCombatTemporalStateStore(saveFilePath), ticksPerSecond)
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
        string? legacyJsonPath = null)
        : this(new SqliteCombatTemporalStateStore(databasePath, slotId, legacyJsonPath), ticksPerSecond)
    {
    }

    private HeadlessCombatRuntime(JsonCombatTemporalStateStore durableStore, decimal ticksPerSecond)
    {
        ArgumentNullException.ThrowIfNull(durableStore);
        _ticksPerSecond = ticksPerSecond;
        var settings = new CombatTemporalSettings(ticksPerSecond);
        durableStore.ConfigureTickRate(settings.TicksPerSecond);
        _stateStore = durableStore;
        _playerCharacters = durableStore;
        _soulWallets = durableStore;
        _playerEnergies = durableStore;
        _playerEnergyService = new PlayerEnergyStateService(durableStore);

        _clock = new ManualGameClock(_stateStore.CurrentInstant);
        _actionScheduler = new CombatEncounterActionScheduler(_clock.Now.Tick);
        _actionInputs = new CombatActionInputRouter(_actionScheduler);
        _spatialSimulation = new CombatSpatialSimulation(_clock.Now.Tick);
        _combatantRegistration = new CombatantRegistrationService(_stateStore, () => Now, saveTransactionStore: durableStore);

        var calculationCoordinator = new CalculationCoordinator();
        _eligibilitySink = new HeadlessMuertebenditaEligibilitySink();
        _eventSink = new HeadlessCombatImpactEventSink();

        // The same durable store receives resolved impact state and temporal commits.
        CombatImpactConsumerRegistration.Register(
            calculationCoordinator,
            durableStore,
            _eligibilitySink,
            _eventSink);

        _impactResolver = new CombatImpactResolutionCoordinator(calculationCoordinator);
        var temporalCoordinator = new CombatTemporalCoordinator(_clock, durableStore, settings);
        _stepCoordinator = new CombatSimulationStepCoordinator(temporalCoordinator);
    }

    /// <summary>
    /// Loads strict, version-matched authored weapon motion content for use by
    /// scheduled geometry impacts and weapon-clash detection. Missing ticks are
    /// never synthesized by the loader or runtime.
    /// </summary>
    public IReadOnlyDictionary<string, CombatWeaponPoseTrack> LoadWeaponMotionTracks(
        string motionAssetPath,
        WeaponArtDefinition weaponArt) =>
        new JsonWeaponMotionCatalog().Load(motionAssetPath, weaponArt);

    public SimulationInstant Now => _clock.Now;

    /// <summary>Encounter action scheduler sharing the host's deterministic logical clock.</summary>
    public CombatEncounterActionScheduler Actions => _actionScheduler;

    /// <summary>Normalized combat command input routed into the encounter scheduler.</summary>
    public CombatActionInputRouter ActionInputs => _actionInputs;

    /// <summary>Authoritative decimal spatial state and root-motion simulation.</summary>
    public CombatSpatialSimulation Spatial => _spatialSimulation;

    /// <summary>Player-character repository sharing the same atomic save document as combat state.</summary>
    public IPlayerCharacterRepository PlayerCharacters => _playerCharacters;

    public ISoulWalletRepository SoulWallets => _soulWallets;

    public IPlayerEnergyStateRepository PlayerEnergies => _playerEnergies;

    public PlayerEnergyStateService PlayerEnergy => _playerEnergyService;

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
        ArgumentNullException.ThrowIfNull(state);
        if (state.LastProcessedAt != Now)
        {
            throw new ArgumentException(
                "A newly registered combatant must use the host's current logical instant.",
                nameof(state));
        }

        _stateStore.Register(state);
        _spatialSimulation.Register(new CombatantSpatialState(
            state.EntityId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
    }

    /// <summary>
    /// Low-level registration with an explicit role so tests/adapters can also
    /// participate in action scheduling when they supply a prebuilt temporal state.
    /// </summary>
    public void RegisterCombatant(CombatTemporalState state, CombatantRole role)
    {
        RegisterCombatant(state);
        _actionScheduler.RegisterCombatant(state.EntityId, role);
    }

    /// <summary>
    /// Creates and registers a player, enemy, or boss from its authoritative
    /// definition. Derived statistics and initial resources are composed here.
    /// </summary>
    public void RegisterCombatant(CombatantDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _combatantRegistration.Register(definition);
        if (definition.BodyCollisionMap is { } bodyCollisionMap)
            _bodyCollisionMaps[definition.EntityId] = bodyCollisionMap;
        else
            _bodyCollisionMaps.Remove(definition.EntityId);
        _actionScheduler.RegisterCombatant(definition.EntityId, definition.Role);
        _spatialSimulation.Register(new CombatantSpatialState(
            definition.EntityId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
    }

    /// <summary>
    /// Reattaches an authoritative character/content definition to combat state
    /// restored from the save file without resetting its temporal values.
    /// </summary>
    public void AttachRestoredCombatant(CombatantDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _combatantRegistration.AttachRestored(definition);
        if (definition.BodyCollisionMap is { } bodyCollisionMap)
            _bodyCollisionMaps[definition.EntityId] = bodyCollisionMap;
        else
            _bodyCollisionMaps.Remove(definition.EntityId);
        _actionScheduler.RegisterCombatant(definition.EntityId, definition.Role);
        _spatialSimulation.Register(new CombatantSpatialState(
            definition.EntityId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
        if (!_stateStore.GetActiveCombatants().Any(state => state.EntityId == definition.EntityId))
            _actionScheduler.SetCombatantActive(definition.EntityId, isActive: false);
    }

    /// <summary>
    /// Updates an attached combatant definition and explicitly supplied resource
    /// transition as one revision-checked temporal-state commit.
    /// </summary>
    public Result<long> UpdateCombatantDefinition(
        CombatantDefinition definition,
        CombatantResourceState updatedResources) =>
        _combatantRegistration.UpdateDefinition(definition, updatedResources);

    /// <summary>
    /// Atomically commits a player's permanent attribute change and matching combat
    /// resource/profile update in the shared save document.
    /// </summary>
    public Result<long> PurchaseAttributePoint(
        PlayerCharacter expectedPlayer,
        PlayerCharacter updatedPlayer,
        SoulWallet expectedWallet,
        CombatantDefinition updatedDefinition,
        CombatantResourceState updatedResources) =>
        _combatantRegistration.PurchaseAttributePoint(
            expectedPlayer, updatedPlayer, expectedWallet, updatedDefinition, updatedResources);

    /// <summary>Includes explicitly reconfigured player energy pools in the atomic progression commit.</summary>
    public Result<long> PurchaseAttributePoint(
        PlayerCharacter expectedPlayer,
        PlayerCharacter updatedPlayer,
        SoulWallet expectedWallet,
        CombatantDefinition updatedDefinition,
        CombatantResourceState updatedResources,
        PlayerEnergyState expectedEnergyState,
        PlayerEnergyState updatedEnergyState) =>
        _combatantRegistration.PurchaseAttributePoint(
            expectedPlayer, updatedPlayer, expectedWallet, updatedDefinition, updatedResources,
            expectedEnergyState, updatedEnergyState);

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
        _combatantRegistration.SetActive(entityId, isActive, Now);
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

        ArgumentNullException.ThrowIfNull(impactRequests);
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
        _stateStore.SetCurrentInstant(nextInstant);
        var previousTick = _clock.Now.Tick;
        _clock.Advance(elapsed);
        for (var tick = previousTick + 1; tick <= _clock.Now.Tick; tick++)
        {
            _spatialSimulation.AdvanceOneTick(tick, _actionScheduler.GetAllActiveActions());
            _actionScheduler.AdvanceTo(tick);
        }

        var activeActionIds = _actionScheduler.GetAllActiveActions()
            .Select(action => action.ActionInstanceId)
            .ToHashSet();
        _weaponImpactLedger.RemoveInactiveActions(activeActionIds);
        _contactRearmTracker.RemoveInactiveActions(activeActionIds);

        return _stepCoordinator.ProcessCurrentInstant(() =>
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
        });
    }

    /// <summary>
    /// Retries only Posture recovery and Impact Debt decay after a revision conflict.
    /// It never resolves or republishes the previous impact batch.
    /// </summary>
    public Result<CombatTemporalProcessingSummary> RetryTemporalPhase() =>
        _stepCoordinator.RetryTemporalPhase();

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
