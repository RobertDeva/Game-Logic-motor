using MythicalExodus.Application.Calculations;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Authoritative store for temporal combat state. Runtime adapters should persist
/// each Update/RecordImpact/TryCommit operation atomically for a combatant.
/// </summary>
public interface ICombatTemporalStateStore : ICombatantCombatStateSink
{
    IReadOnlyList<CombatTemporalState> GetActiveCombatants();

    void Register(CombatTemporalState state);

    /// <summary>
    /// Records an already-resolved impact and its pressure flag as one state change.
    /// The flag remains set until a temporal interval is successfully committed.
    /// </summary>
    void RecordImpact(
        EntityId entityId,
        CombatantResourceState resources,
        decimal impactDebt,
        decimal posturePressureApplied);

    /// <summary>
    /// Commits a temporal update only if the stored revision still matches expectedState.
    /// </summary>
    bool TryCommit(CombatTemporalState expectedState, CombatTemporalState updatedState);
}

/// <summary>
/// Reference in-memory implementation. A production world/save adapter can implement
/// ICombatTemporalStateStore with durable storage while preserving the same atomic contract.
/// </summary>
public sealed class InMemoryCombatTemporalStateStore : ICombatTemporalStateStore
{
    private readonly object _gate = new();
    private readonly Dictionary<EntityId, CombatTemporalState> _states = [];

    public IReadOnlyList<CombatTemporalState> GetActiveCombatants()
    {
        lock (_gate)
            return _states.Values.ToArray();
    }

    public void Register(CombatTemporalState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        lock (_gate)
        {
            if (!_states.TryAdd(state.EntityId, state))
                throw new InvalidOperationException($"Combatant '{state.EntityId}' is already registered.");
        }
    }

    public void Update(EntityId entityId, CombatantResourceState resources, decimal impactDebt) =>
        RecordImpact(entityId, resources, impactDebt, 0m);

    public void RecordImpact(
        EntityId entityId,
        CombatantResourceState resources,
        decimal impactDebt,
        decimal posturePressureApplied)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentOutOfRangeException.ThrowIfNegative(impactDebt);
        if (impactDebt > 1m)
            throw new ArgumentOutOfRangeException(nameof(impactDebt));
        ArgumentOutOfRangeException.ThrowIfNegative(posturePressureApplied);

        lock (_gate)
        {
            if (!_states.TryGetValue(entityId, out var current))
                throw new KeyNotFoundException($"Combatant '{entityId}' is not registered in the temporal state store.");

            _states[entityId] = current.WithImpact(resources, impactDebt, posturePressureApplied);
        }
    }

    public bool TryCommit(CombatTemporalState expectedState, CombatTemporalState updatedState)
    {
        ArgumentNullException.ThrowIfNull(expectedState);
        ArgumentNullException.ThrowIfNull(updatedState);
        if (expectedState.EntityId != updatedState.EntityId)
            throw new ArgumentException("A temporal update cannot change combatant identity.", nameof(updatedState));
        if (updatedState.Revision != checked(expectedState.Revision + 1))
            throw new ArgumentException("A temporal update must advance the revision exactly once.", nameof(updatedState));

        lock (_gate)
        {
            if (!_states.TryGetValue(expectedState.EntityId, out var current) ||
                current.Revision != expectedState.Revision)
                return false;

            _states[expectedState.EntityId] = updatedState;
            return true;
        }
    }
}
