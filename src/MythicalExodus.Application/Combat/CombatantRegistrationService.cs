using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Progression;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Application.Resources;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Application.Statistics;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Architecture;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Composes authoritative combatant profiles with derived statistics and the
/// temporal state store. Character/enemy progression remains owned by its
/// source system; this service creates and rehydrates the combat-facing view.
/// </summary>
public sealed class CombatantRegistrationService
{
    private readonly object _gate = new();
    private readonly ICombatTemporalStateStore _stateStore;
    private readonly Func<SimulationInstant> _currentInstant;
    private readonly DerivedStatisticsProjectionCache _statisticsProjectionCache;
    private readonly IGameSaveTransactionStore? _saveTransactionStore;
    private readonly IPlayerCombatSurvivalStateRepository? _combatSurvivalRepository;
    private readonly DataOwnershipGuard _ownershipGuard;
    private readonly ProgressionCostCalculator _progressionCostCalculator;
    private readonly DerivedStatisticsContractFactory _contractFactory;
    private readonly CombatantResourceFactory _resourceFactory;
    private readonly Dictionary<EntityId, CombatantComposition> _definitions = [];
    private readonly HashSet<EntityId> _activeDefinitions = [];

    public CombatantRegistrationService(
        ICombatTemporalStateStore stateStore,
        Func<SimulationInstant> currentInstant,
        DerivedStatisticsCalculator? statisticsCalculator = null,
        DerivedStatisticsContractFactory? contractFactory = null,
        CombatantResourceFactory? resourceFactory = null,
        DerivedStatisticsProjectionCache? statisticsProjectionCache = null,
        IGameSaveTransactionStore? saveTransactionStore = null,
        DataOwnershipGuard? ownershipGuard = null,
        ProgressionCostCalculator? progressionCostCalculator = null,
        IPlayerCombatSurvivalStateRepository? combatSurvivalRepository = null)
    {
        _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        _currentInstant = currentInstant ?? throw new ArgumentNullException(nameof(currentInstant));
        _statisticsProjectionCache = statisticsProjectionCache ?? new DerivedStatisticsProjectionCache(statisticsCalculator);
        _saveTransactionStore = saveTransactionStore ?? stateStore as IGameSaveTransactionStore;
        _combatSurvivalRepository = combatSurvivalRepository;
        _ownershipGuard = ownershipGuard ?? CurrentDataOwnershipCatalog.CreateGuard();
        _progressionCostCalculator = progressionCostCalculator ?? new ProgressionCostCalculator();
        EnsureCombatStateOwnership();
        _contractFactory = contractFactory ?? new DerivedStatisticsContractFactory();
        _resourceFactory = resourceFactory ?? new CombatantResourceFactory();
    }

    /// <summary>Creates and registers a new combatant at the host's current logical instant.</summary>
    public void Register(CombatantDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        EnsureCombatStateOwnership();
        lock (_gate)
        {
            if (_definitions.ContainsKey(definition.EntityId))
                throw new InvalidOperationException($"Combatant '{definition.EntityId}' already has an attached authoritative definition.");

            var composition = Compose(definition, previewStatistics: true);
            if (definition.Role == CombatantRole.Player &&
                _combatSurvivalRepository?.LoadCombatSurvivalState(definition.EntityId) is { } savedSurvival)
            {
                if (!MatchesPostureProfile(savedSurvival.Resources.Posture, composition.Resources.Posture) ||
                    !MatchesRemainingVitalityProfile(savedSurvival.Resources.Vitality, composition.Resources.Vitality))
                    throw new InvalidOperationException(
                        $"The saved player Vitality/Posture profile for '{definition.EntityId}' does not match its authoritative character definition.");
                composition = composition with { Resources = savedSurvival.Resources };
            }

            var state = new CombatTemporalState(
                definition.EntityId,
                composition.Resources,
                composition.Contracts.Resources,
                impactDebt: 0m,
                debtCapacity: definition.ImpactDebtCapacity,
                debtDecayTimeSeconds: definition.ImpactDebtDecayTimeSeconds,
                lastProcessedAt: _currentInstant());

            _stateStore.Register(state);
            _definitions.Add(definition.EntityId, composition);
            _activeDefinitions.Add(definition.EntityId);
            _statisticsProjectionCache.GetOrUpdate(definition.EntityId, definition.Attributes);
        }
    }

    /// <summary>
    /// Reattaches a character/enemy definition to a temporal state restored from
    /// save data. It never resets current Vitality, Posture, debt, revision or time.
    /// </summary>
    public void AttachRestored(CombatantDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        EnsureCombatStateOwnership();

        lock (_gate)
        {
            if (_definitions.ContainsKey(definition.EntityId))
                throw new InvalidOperationException($"Combatant '{definition.EntityId}' already has an attached authoritative definition.");

            var composition = Compose(definition, previewStatistics: true);
            if (!_stateStore.TryGet(definition.EntityId, out var restored) || restored is null)
                throw new KeyNotFoundException($"No persisted combat state exists for '{definition.EntityId}'.");
            if (restored.ResourceStatistics != composition.Contracts.Resources)
                throw new InvalidOperationException(
                    $"The restored resource-statistics contract for '{definition.EntityId}' does not match its authoritative character definition.");
            if (restored.DebtCapacity != definition.ImpactDebtCapacity ||
                restored.DebtDecayTimeSeconds != definition.ImpactDebtDecayTimeSeconds)
                throw new InvalidOperationException(
                    $"The restored Impact Debt policy for '{definition.EntityId}' does not match its authoritative character definition.");
            if (!MatchesPostureProfile(restored.Resources.Posture, composition.Resources.Posture) ||
                !MatchesRemainingVitalityProfile(
                    restored.Resources.Vitality,
                    composition.Resources.Vitality))
                throw new InvalidOperationException(
                    $"The restored Vitality/Posture profile for '{definition.EntityId}' does not match its authoritative encounter definition.");

            _definitions.Add(definition.EntityId, composition);
            if (_stateStore.GetActiveCombatants().Any(active => active.EntityId == definition.EntityId))
                _activeDefinitions.Add(definition.EntityId);
            _statisticsProjectionCache.GetOrUpdate(definition.EntityId, definition.Attributes);
        }
    }

    /// <summary>
    /// Updates an attached definition and its resource capacities as one revision-checked
    /// state commit. The caller must supply the new resource values explicitly; this
    /// operation never decides whether current Vitality or Posture is preserved or refilled.
    /// </summary>
    public Result<long> UpdateDefinition(
        CombatantDefinition definition,
        CombatantResourceState updatedResources)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(updatedResources);
        EnsureCombatStateOwnership();

        lock (_gate)
        {
            if (!_definitions.TryGetValue(definition.EntityId, out var currentComposition))
            {
                return Result<long>.Failure(new GameError(
                    "combatant.definition_not_attached",
                    "The combatant has no attached definition to update."));
            }

            if (!_stateStore.TryGet(definition.EntityId, out var currentState) || currentState is null)
            {
                return Result<long>.Failure(new GameError(
                    "combatant.temporal_state_missing",
                    "The combatant has no temporal state to update."));
            }

            if (definition.Role != currentComposition.Definition.Role)
            {
                return Result<long>.Failure(new GameError(
                    "combatant.role_change_not_supported",
                    "An attached combatant cannot change its role during a definition update."));
            }

            if (definition.ImpactDebtCapacity != currentState.DebtCapacity ||
                definition.ImpactDebtDecayTimeSeconds != currentState.DebtDecayTimeSeconds)
            {
                return Result<long>.Failure(new GameError(
                    "combatant.impact_debt_policy_change_not_supported",
                    "Impact Debt policy cannot change during an attached combatant definition update."));
            }

            // Build the candidate profile without publishing it to the shared projection cache.
            // Invalid resource transitions and failed temporal CAS must leave the registered
            // derived-statistics projection aligned with the currently committed definition.
            var composition = Compose(definition, previewStatistics: true);
            if (!MatchesPostureProfile(updatedResources.Posture, composition.Resources.Posture) ||
                !MatchesRemainingVitalityProfile(updatedResources.Vitality, composition.Resources.Vitality))
            {
                return Result<long>.Failure(new GameError(
                    "combatant.resource_transition_mismatch",
                    "The supplied Vitality/Posture state must use the updated profile's resource identifiers and maximums."));
            }

            var updatedState = new CombatTemporalState(
                definition.EntityId,
                updatedResources,
                composition.Contracts.Resources,
                currentState.ImpactDebt,
                currentState.DebtCapacity,
                currentState.DebtDecayTimeSeconds,
                currentState.LastProcessedAt,
                currentState.PressureReceivedSinceLastUpdate,
                checked(currentState.Revision + 1));

            if (!_stateStore.TryCommit(currentState, updatedState))
            {
                return Result<long>.Failure(new GameError(
                    "combatant.revision_conflict",
                    "The combatant changed before the definition update could be committed. Refresh and retry."));
            }

            _statisticsProjectionCache.GetOrUpdate(definition.EntityId, definition.Attributes);
            _definitions[definition.EntityId] = composition with { Resources = updatedResources };
            return Result<long>.Success(updatedState.Revision);
        }
    }

    /// <summary>
    /// Atomically updates a player's permanent attributes and attached combat profile.
    /// The caller supplies the resource transition explicitly; no healing policy is inferred.
    /// </summary>
    public Result<long> PurchaseAttributePoint(
        PlayerCharacter expectedPlayer,
        PlayerCharacter updatedPlayer,
        SoulWallet expectedWallet,
        CombatantDefinition updatedDefinition,
        CombatantResourceState updatedResources,
        PlayerEnergyState? expectedEnergyState = null,
        PlayerEnergyState? updatedEnergyState = null)
    {
        ArgumentNullException.ThrowIfNull(expectedPlayer);
        ArgumentNullException.ThrowIfNull(updatedPlayer);
        ArgumentNullException.ThrowIfNull(expectedWallet);
        ArgumentNullException.ThrowIfNull(updatedDefinition);
        ArgumentNullException.ThrowIfNull(updatedResources);
        if ((expectedEnergyState is null) != (updatedEnergyState is null))
            return Result<long>.Failure(new GameError(
                "character.progression.energy_snapshot_pair_required",
                "Expected and updated player energy snapshots must be supplied together."));
        EnsureCombatStateOwnership();
        EnsurePlayerStateOwnership();
        EnsureSoulWalletOwnership();
        var energyRepository = _stateStore as IPlayerEnergyStateRepository;
        if (expectedEnergyState is not null)
        {
            if (energyRepository is null)
                return Result<long>.Failure(new GameError(
                    "character.progression.energy_store_unavailable",
                    "The configured save store does not support player energy persistence."));
            EnsurePlayerEnergyOwnership();
        }
        else if (energyRepository?.LoadEnergyState(expectedPlayer.Id) is not null)
        {
            return Result<long>.Failure(new GameError(
                "character.progression.energy_state_required",
                "This player has an authoritative energy state; progression must include its expected and updated snapshots."));
        }

        if (expectedPlayer.Id != updatedPlayer.Id ||
            expectedPlayer.Class != updatedPlayer.Class ||
            expectedPlayer.InitialAttributes != updatedPlayer.InitialAttributes ||
            expectedPlayer.IsActive != updatedPlayer.IsActive)
        {
            return Result<long>.Failure(new GameError(
                "character.progression.immutable_state_changed",
                "A progression transaction may change permanent attributes only; identity, class, starting baseline and lifecycle must remain unchanged."));
        }

        if (expectedWallet.PlayerId != expectedPlayer.Id)
        {
            return Result<long>.Failure(new GameError(
                "character.progression.wallet_owner_mismatch",
                "The Soul wallet must belong to the player whose attribute is being increased."));
        }

        if (updatedPlayer.Level != expectedPlayer.Level + 1)
        {
            return Result<long>.Failure(new GameError(
                "character.progression.single_point_required",
                "A paid progression operation must increase exactly one permanent attribute point."));
        }

        var soulCost = _progressionCostCalculator.GetCostForTargetLevel(updatedPlayer.Level);
        var walletDebit = expectedWallet.TryDebit(soulCost);
        if (walletDebit.IsFailure)
            return Result<long>.Failure(walletDebit.Error!);
        var updatedWallet = walletDebit.Value;

        if (_saveTransactionStore is null)
        {
            return Result<long>.Failure(new GameError(
                "character.progression.atomic_store_unavailable",
                "The configured save store does not support atomic character, Soul wallet and combat transactions."));
        }

        if (expectedPlayer.Id != updatedPlayer.Id ||
            updatedPlayer.Id != updatedDefinition.EntityId ||
            updatedDefinition.Role != CombatantRole.Player ||
            updatedDefinition.Attributes != updatedPlayer.Attributes)
        {
            return Result<long>.Failure(new GameError(
                "character.progression.identity_or_profile_mismatch",
                "The updated player, combatant definition and entity identity must describe the same player state."));
        }

        lock (_gate)
        {
            if (!_definitions.TryGetValue(updatedDefinition.EntityId, out var currentComposition) ||
                currentComposition.Definition.Role != CombatantRole.Player)
            {
                return Result<long>.Failure(new GameError(
                    "combatant.player_definition_not_attached",
                    "The player has no attached combat definition to update."));
            }

            if (!_stateStore.TryGet(updatedDefinition.EntityId, out var currentState) || currentState is null)
            {
                return Result<long>.Failure(new GameError(
                    "combatant.temporal_state_missing",
                    "The player has no temporal state to update."));
            }

            if (updatedDefinition.ImpactDebtCapacity != currentState.DebtCapacity ||
                updatedDefinition.ImpactDebtDecayTimeSeconds != currentState.DebtDecayTimeSeconds)
            {
                return Result<long>.Failure(new GameError(
                    "combatant.impact_debt_policy_change_not_supported",
                    "Impact Debt policy cannot change during a player progression update."));
            }

            var composition = Compose(updatedDefinition, previewStatistics: true);
            if (updatedResources.Posture.Id != composition.Resources.Posture.Id ||
                updatedResources.Posture.Maximum != composition.Resources.Posture.Maximum ||
                !MatchesRemainingVitalityProfile(updatedResources.Vitality, composition.Resources.Vitality))
            {
                return Result<long>.Failure(new GameError(
                    "combatant.resource_transition_mismatch",
                    "The supplied Vitality/Posture state must use the updated profile's resource identifiers and maximums."));
            }

            if (expectedEnergyState is not null)
            {
                if (expectedEnergyState.PlayerId != expectedPlayer.Id ||
                    updatedEnergyState!.PlayerId != expectedPlayer.Id ||
                    updatedEnergyState.Revision != checked(expectedEnergyState.Revision + 1))
                {
                    return Result<long>.Failure(new GameError(
                        "character.progression.energy_snapshot_invalid",
                        "The expected and updated energy states must belong to this player and advance the energy revision exactly once."));
                }

                if (energyRepository!.LoadEnergyState(expectedPlayer.Id) != expectedEnergyState)
                {
                    return Result<long>.Failure(new GameError(
                        "character.progression.revision_conflict",
                        "The player energy state changed before progression could commit. Refresh all participant snapshots and retry."));
                }

                var energyStatistics = composition.Contracts.Resources;
                if (updatedEnergyState.Aura.Maximum != energyStatistics.MaximumAura.Value ||
                    updatedEnergyState.Mana.Maximum != energyStatistics.MaximumMana.Value ||
                    updatedEnergyState.Prana.Maximum != energyStatistics.MaximumPrana.Value ||
                    updatedEnergyState.NaturalEnergy.Maximum != energyStatistics.MaximumNaturalEnergy.Value ||
                    updatedEnergyState.AstralPower.Maximum != energyStatistics.MaximumAstralPower.Value ||
                    updatedEnergyState.AbyssalEnergy.Maximum != energyStatistics.MaximumAbyssalEnergy.Value)
                {
                    return Result<long>.Failure(new GameError(
                        "character.progression.energy_maximum_mismatch",
                        "The updated energy pools must use the maxima derived from the updated player attributes."));
                }
            }

            var updatedState = new CombatTemporalState(
                updatedDefinition.EntityId,
                updatedResources,
                composition.Contracts.Resources,
                currentState.ImpactDebt,
                currentState.DebtCapacity,
                currentState.DebtDecayTimeSeconds,
                currentState.LastProcessedAt,
                currentState.PressureReceivedSinceLastUpdate,
                checked(currentState.Revision + 1));

            if (!_saveTransactionStore.TryCommitPlayerProgression(
                    expectedPlayer,
                    updatedPlayer,
                    expectedWallet,
                    updatedWallet,
                    currentState,
                    updatedState,
                    expectedEnergyState,
                    updatedEnergyState))
            {
                return Result<long>.Failure(new GameError(
                    "character.progression.revision_conflict",
                    "The player, Soul wallet, energy or combat state changed before progression could commit. Refresh all participant snapshots and retry."));
            }

            // The durable transaction is now authoritative. Publish the rebuildable
            // derived-statistics projection only after it succeeds.
            _statisticsProjectionCache.GetOrUpdate(updatedDefinition.EntityId, updatedDefinition.Attributes);
            _definitions[updatedDefinition.EntityId] = composition with { Resources = updatedResources };
            return Result<long>.Success(updatedState.Revision);
        }
    }

    /// <summary>Builds a fresh impact context from the attached definition and latest stored state.</summary>
    public Result<CombatantImpactContext> CreateImpactContext(EntityId entityId)
    {
        lock (_gate)
        {
            if (!_definitions.TryGetValue(entityId, out var composition))
            {
                return Result<CombatantImpactContext>.Failure(new GameError(
                    "combatant.definition_not_attached",
                    "The combatant has no authoritative character or encounter definition attached."));
            }

            if (!_activeDefinitions.Contains(entityId))
            {
                return Result<CombatantImpactContext>.Failure(new GameError(
                    "combatant.not_active",
                    "The combatant is persisted but is not active in the current encounter."));
            }

            if (!_stateStore.TryGet(entityId, out var state) || state is null)
            {
                return Result<CombatantImpactContext>.Failure(new GameError(
                    "combatant.temporal_state_missing",
                    "The combatant has no registered temporal state."));
            }

            return Result<CombatantImpactContext>.Success(new CombatantImpactContext(
                entityId,
                composition.Definition.Role,
                composition.Definition.Attributes,
                state.Resources,
                composition.Contracts.Defense,
                composition.Contracts.Resonance,
                composition.Contracts.Offense,
                composition.Definition.HasShield,
                composition.Definition.EquipmentAbsorptionLog,
                composition.Definition.GuardAlignmentLog,
                state.ImpactDebt,
                state.DebtCapacity,
                state.DebtDecayTimeSeconds,
                state.Revision));
        }
    }

    /// <summary>Changes encounter participation while keeping the profile cache coherent.</summary>
    public void SetActive(EntityId entityId, bool isActive, SimulationInstant currentInstant)
    {
        EnsureCombatStateOwnership();
        lock (_gate)
        {
            _stateStore.SetActive(entityId, isActive, currentInstant);
            if (!_definitions.ContainsKey(entityId))
                return;

            if (isActive)
                _activeDefinitions.Add(entityId);
            else
                _activeDefinitions.Remove(entityId);
        }
    }

    public ProgressionCostCalculator ProgressionCosts => _progressionCostCalculator;

    public bool IsDefinitionAttached(EntityId entityId)
    {
        lock (_gate)
            return _definitions.ContainsKey(entityId);
    }

    public bool IsPlayerDefinitionAttached(EntityId entityId)
    {
        lock (_gate)
            return _definitions.TryGetValue(entityId, out var composition) &&
                   composition.Definition.Role == CombatantRole.Player;
    }

    public bool IsPlayerDefinitionCompatible(PlayerCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        lock (_gate)
            return _definitions.TryGetValue(character.Id, out var composition) &&
                   composition.Definition.Role == CombatantRole.Player &&
                   composition.Definition.Attributes == character.Attributes;
    }

    private static bool MatchesPostureProfile(ResourcePool actual, ResourcePool configured) =>
        actual.Id == configured.Id &&
        actual.Maximum == configured.Maximum;

    private static bool MatchesRemainingVitalityProfile(
        VitalityTrack restored,
        VitalityTrack configured)
    {
        var actualBars = restored.Bars;
        var configuredBars = configured.Bars;

        // Consumed bars are permanently removed from the active track. A restored
        // track must therefore be a suffix of the original encounter profile.
        if (actualBars.Count > configuredBars.Count)
            return false;
        if (actualBars.Count == 0)
            return true;

        var configuredSuffix = configuredBars.Skip(configuredBars.Count - actualBars.Count).ToArray();
        return configuredSuffix.Select(bar => bar.Id).SequenceEqual(actualBars.Select(bar => bar.Id)) &&
               configuredSuffix.Select(bar => bar.Maximum).SequenceEqual(actualBars.Select(bar => bar.Maximum));
    }

    private void EnsurePlayerStateOwnership()
    {
        var owner = new DataOwnerId("PlayerCharacter");
        _ownershipGuard.EnsureOwner(new AuthoritativeDataKey("character.identity"), owner);
        _ownershipGuard.EnsureOwner(new AuthoritativeDataKey("character.class"), owner);
        _ownershipGuard.EnsureOwner(new AuthoritativeDataKey("character.attributes"), owner);
        _ownershipGuard.EnsureOwner(new AuthoritativeDataKey("character.lifecycle"), owner);
    }

    private void EnsureSoulWalletOwnership() =>
        _ownershipGuard.EnsureOwner(
            new AuthoritativeDataKey("economy.souls"),
            new DataOwnerId("SoulWallet"));

    private void EnsurePlayerEnergyOwnership() =>
        _ownershipGuard.EnsureOwner(
            new AuthoritativeDataKey("player.energy"),
            new DataOwnerId("PlayerEnergyState"));

    private void EnsureCombatStateOwnership()
    {
        var owner = new DataOwnerId("ICombatTemporalStateStore");
        _ownershipGuard.EnsureOwner(new AuthoritativeDataKey("combat.participation"), owner);
        _ownershipGuard.EnsureOwner(new AuthoritativeDataKey("combat.vitality"), owner);
        _ownershipGuard.EnsureOwner(new AuthoritativeDataKey("combat.posture"), owner);
        _ownershipGuard.EnsureOwner(new AuthoritativeDataKey("combat.impact-debt"), owner);
        _ownershipGuard.EnsureOwner(new AuthoritativeDataKey("combat.logical-time"), owner);
    }

    private CombatantComposition Compose(CombatantDefinition definition, bool previewStatistics = false)
    {
        var snapshot = previewStatistics
            ? _statisticsProjectionCache.Preview(definition.Attributes)
            : _statisticsProjectionCache.GetOrUpdate(definition.EntityId, definition.Attributes).Snapshot;
        var contracts = _contractFactory.Create(snapshot);
        var resources = _resourceFactory.Create(
            definition.EntityId,
            contracts.Resources,
            definition.VitalityBarMaximums.Count == 0 ? null : definition.VitalityBarMaximums,
            definition.MaximumPosture);

        return new CombatantComposition(definition, contracts, resources);
    }

    private sealed record CombatantComposition(
        CombatantDefinition Definition,
        DerivedStatisticsContracts Contracts,
        CombatantResourceState Resources);
}
