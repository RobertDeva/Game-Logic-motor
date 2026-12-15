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
