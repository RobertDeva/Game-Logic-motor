using System.Text.Json;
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
    SimulationInstant CurrentInstant { get; }

    /// <summary>Persists the host's monotonic logical clock checkpoint.</summary>
    void SetCurrentInstant(SimulationInstant instant);

    IReadOnlyList<CombatTemporalState> GetAllCombatants();

    IReadOnlyList<CombatTemporalState> GetActiveCombatants();

    bool TryGet(EntityId entityId, out CombatTemporalState? state);

    void Register(CombatTemporalState state);

    /// <summary>
    /// Changes encounter participation without deleting the persistent combatant.
    /// Activation resets the temporal baseline to the supplied current logical instant.
    /// </summary>
    void SetActive(EntityId entityId, bool isActive, SimulationInstant currentInstant);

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
    /// Atomically applies every participant mutation for one impact. Repeating an
    /// already committed ImpactId is a successful no-op; stale revisions reject
    /// the entire batch without changing any combatant.
    /// </summary>
    bool CommitImpactBatch(
        Guid impactId,
        IReadOnlyList<CombatantImpactStateMutation> mutations,
        CombatImpactResolutionResult resolution);

    bool CommitImpactBatch(
        Guid impactId,
        IReadOnlyList<CombatantImpactStateMutation> mutations,
        CombatImpactResolutionResult resolution,
        string requestFingerprint) =>
        CommitImpactBatch(impactId, mutations, resolution);

    IReadOnlyList<CombatImpactOutboxEntry> GetPendingImpactOutbox();

    bool MarkImpactOutboxDelivered(Guid impactId);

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
    private readonly HashSet<EntityId> _activeCombatants = [];
    private readonly HashSet<Guid> _committedImpactIds = [];
    private readonly Dictionary<Guid, string> _committedImpactFingerprints = [];
    private readonly List<CombatImpactOutboxEntry> _pendingImpactOutbox = [];
    private SimulationInstant _currentInstant = SimulationInstant.Zero;

    public SimulationInstant CurrentInstant
    {
        get
        {
            lock (_gate)
                return _currentInstant;
        }
    }

    public void SetCurrentInstant(SimulationInstant instant)
    {
        lock (_gate)
        {
            if (instant.Tick < _currentInstant.Tick)
                throw new InvalidOperationException("The persisted combat clock cannot move backwards.");
            _currentInstant = instant;
        }
    }

    public IReadOnlyList<CombatTemporalState> GetAllCombatants()
    {
        lock (_gate)
            return _states.Values.OrderBy(state => state.EntityId.Value).ToArray();
    }

    public IReadOnlyList<CombatTemporalState> GetActiveCombatants()
    {
        lock (_gate)
            return _states.Values
                .Where(state => _activeCombatants.Contains(state.EntityId))
                .OrderBy(state => state.EntityId.Value)
                .ToArray();
    }

    public bool TryGet(EntityId entityId, out CombatTemporalState? state)
    {
        lock (_gate)
            return _states.TryGetValue(entityId, out state);
    }

    public void Register(CombatTemporalState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        lock (_gate)
        {
            if (!_states.TryAdd(state.EntityId, state))
                throw new InvalidOperationException($"Combatant '{state.EntityId}' is already registered.");
            _activeCombatants.Add(state.EntityId);
            if (state.LastProcessedAt.Tick > _currentInstant.Tick)
                _currentInstant = state.LastProcessedAt;
        }
    }

    public void SetActive(EntityId entityId, bool isActive, SimulationInstant currentInstant)
    {
        lock (_gate)
        {
            if (!_states.TryGetValue(entityId, out var current))
                throw new KeyNotFoundException($"Combatant '{entityId}' is not registered in the temporal state store.");

            if (isActive && currentInstant.Tick < current.LastProcessedAt.Tick)
                throw new InvalidOperationException("A combatant cannot be reactivated before its last processed instant.");

            var wasActive = _activeCombatants.Contains(entityId);
            if (wasActive == isActive)
                return;

            var updated = new CombatTemporalState(
                current.EntityId,
                current.Resources,
                current.ResourceStatistics,
                current.ImpactDebt,
                current.DebtCapacity,
                current.DebtDecayTimeSeconds,
                isActive ? currentInstant : current.LastProcessedAt,
                current.PressureReceivedSinceLastUpdate,
                checked(current.Revision + 1));
            _states[entityId] = updated;

            if (isActive)
            {
                _activeCombatants.Add(entityId);
                if (currentInstant.Tick > _currentInstant.Tick)
                    _currentInstant = currentInstant;
            }
            else
            {
                _activeCombatants.Remove(entityId);
            }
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

    public bool CommitImpactBatch(
        Guid impactId,
        IReadOnlyList<CombatantImpactStateMutation> mutations,
        CombatImpactResolutionResult resolution) =>
        CommitImpactBatch(impactId, mutations, resolution, ComputeImpactFingerprint(mutations, resolution));

    public bool CommitImpactBatch(
        Guid impactId,
        IReadOnlyList<CombatantImpactStateMutation> mutations,
        CombatImpactResolutionResult resolution,
        string requestFingerprint)
    {
        if (string.IsNullOrWhiteSpace(requestFingerprint))
            throw new ArgumentException("An impact request fingerprint is required.", nameof(requestFingerprint));
        if (impactId == Guid.Empty)
            throw new ArgumentException("An impact transaction requires a stable identifier.", nameof(impactId));
        ArgumentNullException.ThrowIfNull(mutations);
        ArgumentNullException.ThrowIfNull(resolution);
        if (mutations.Any(mutation => mutation is null))
            throw new ArgumentException("An impact batch cannot contain null mutations.", nameof(mutations));
        if (mutations.Select(mutation => mutation.EntityId).Distinct().Count() != mutations.Count)
            throw new ArgumentException("An impact batch can mutate each combatant at most once.", nameof(mutations));

        lock (_gate)
        {
            if (_committedImpactIds.Contains(impactId))
            {
                if (!_committedImpactFingerprints.TryGetValue(impactId, out var existingFingerprint) ||
                    !string.Equals(existingFingerprint, requestFingerprint, StringComparison.Ordinal))
                    throw new InvalidOperationException("The ImpactId is already committed with different or unverifiable request content.");
                return true;
            }

            var updates = new List<CombatTemporalState>(mutations.Count);
            foreach (var mutation in mutations)
            {
                if (!_states.TryGetValue(mutation.EntityId, out var current) ||
                    current.Revision != mutation.ExpectedRevision)
                    return false;
                ArgumentNullException.ThrowIfNull(mutation.Resources);
                ArgumentOutOfRangeException.ThrowIfNegative(mutation.ImpactDebt);
                if (mutation.ImpactDebt > 1m)
                    throw new ArgumentOutOfRangeException(nameof(mutations), "Impact Debt must be between zero and one.");
                ArgumentOutOfRangeException.ThrowIfNegative(mutation.PosturePressureApplied);
                updates.Add(current.WithImpact(
                    mutation.Resources,
                    mutation.ImpactDebt,
                    mutation.PosturePressureApplied));
            }

            foreach (var update in updates)
                _states[update.EntityId] = update;
            _committedImpactIds.Add(impactId);
            _committedImpactFingerprints.Add(impactId, requestFingerprint);
            _pendingImpactOutbox.Add(new CombatImpactOutboxEntry(
                impactId,
                resolution,
                mutations.Select(mutation => new CombatantEligibilityUpdate(
                    mutation.EntityId,
                    mutation.MuertebenditaEligible)).ToArray()));
            return true;
        }
    }

    private static string ComputeImpactFingerprint(
        IReadOnlyList<CombatantImpactStateMutation> mutations,
        CombatImpactResolutionResult resolution)
    {
        var canonical = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Mutations = mutations.OrderBy(mutation => mutation.EntityId.Value).ToArray(),
            Resolution = resolution
        });
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(canonical));
    }

    public IReadOnlyList<CombatImpactOutboxEntry> GetPendingImpactOutbox()
    {
        lock (_gate)
            return Array.AsReadOnly(_pendingImpactOutbox.ToArray());
    }

    public bool MarkImpactOutboxDelivered(Guid impactId)
    {
        lock (_gate)
        {
            var index = _pendingImpactOutbox.FindIndex(entry => entry.ImpactId == impactId);
            if (index < 0)
                return false;
            _pendingImpactOutbox.RemoveAt(index);
            return true;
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
