using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Application.Statistics;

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
        DerivedStatisticsProjectionCache? statisticsProjectionCache = null)
    {
        _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        _currentInstant = currentInstant ?? throw new ArgumentNullException(nameof(currentInstant));
        _statisticsProjectionCache = statisticsProjectionCache ?? new DerivedStatisticsProjectionCache(statisticsCalculator);
        _contractFactory = contractFactory ?? new DerivedStatisticsContractFactory();
        _resourceFactory = resourceFactory ?? new CombatantResourceFactory();
    }

    /// <summary>Creates and registers a new combatant at the host's current logical instant.</summary>
    public void Register(CombatantDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        lock (_gate)
        {
            if (_definitions.ContainsKey(definition.EntityId))
                throw new InvalidOperationException($"Combatant '{definition.EntityId}' already has an attached authoritative definition.");

            var composition = Compose(definition);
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
        }
    }

    /// <summary>
    /// Reattaches a character/enemy definition to a temporal state restored from
    /// save data. It never resets current Vitality, Posture, debt, revision or time.
    /// </summary>
    public void AttachRestored(CombatantDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        lock (_gate)
        {
            if (_definitions.ContainsKey(definition.EntityId))
                throw new InvalidOperationException($"Combatant '{definition.EntityId}' already has an attached authoritative definition.");

            var composition = Compose(definition);
            if (!_stateStore.TryGet(definition.EntityId, out var restored) || restored is null)
                throw new KeyNotFoundException($"No persisted combat state exists for '{definition.EntityId}'.");
            if (restored.ResourceStatistics != composition.Contracts.Resources)
                throw new InvalidOperationException(
                    $"The restored resource-statistics contract for '{definition.EntityId}' does not match its authoritative character definition.");
            if (restored.DebtCapacity != definition.ImpactDebtCapacity ||
                restored.DebtDecayTimeSeconds != definition.ImpactDebtDecayTimeSeconds)
                throw new InvalidOperationException(
                    $"The restored Impact Debt policy for '{definition.EntityId}' does not match its authoritative character definition.");
            if (restored.Resources.Posture.Maximum != composition.Resources.Posture.Maximum ||
                !MatchesRemainingVitalityProfile(
                    restored.Resources.Vitality,
                    composition.Resources.Vitality))
                throw new InvalidOperationException(
                    $"The restored Vitality/Posture profile for '{definition.EntityId}' does not match its authoritative encounter definition.");

            _definitions.Add(definition.EntityId, composition);
            if (_stateStore.GetActiveCombatants().Any(active => active.EntityId == definition.EntityId))
                _activeDefinitions.Add(definition.EntityId);
        }
    }

    /// <summary>Builds a fresh impact context from the attached definition and latest stored state.</summary>
    public Result<CombatantImpactContext> CreateImpactContext(EntityId entityId)
    {
        CombatantComposition? composition;
        lock (_gate)
        {
            if (!_definitions.TryGetValue(entityId, out composition))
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

    /// <summary>Changes encounter participation while keeping the profile cache coherent.</summary>
    public void SetActive(EntityId entityId, bool isActive, SimulationInstant currentInstant)
    {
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

    public bool IsDefinitionAttached(EntityId entityId)
    {
        lock (_gate)
            return _definitions.ContainsKey(entityId);
    }

    private static bool MatchesRemainingVitalityProfile(
        VitalityTrack restored,
        VitalityTrack configured)
    {
        var actualMaximums = restored.Bars.Select(bar => bar.Maximum).ToArray();
        var configuredMaximums = configured.Bars.Select(bar => bar.Maximum).ToArray();

        // Consumed bars are permanently removed from the active track. A restored
        // track must therefore be a suffix of the original encounter profile.
        if (actualMaximums.Length > configuredMaximums.Length)
            return false;
        if (actualMaximums.Length == 0)
            return true;

        return configuredMaximums
            .Skip(configuredMaximums.Length - actualMaximums.Length)
            .SequenceEqual(actualMaximums);
    }

    private CombatantComposition Compose(CombatantDefinition definition)
    {
        var snapshot = _statisticsProjectionCache.GetOrUpdate(definition.EntityId, definition.Attributes).Snapshot;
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
