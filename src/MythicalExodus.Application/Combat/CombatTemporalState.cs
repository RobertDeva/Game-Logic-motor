using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Authoritative temporal metadata for one combatant. Resources and Impact Debt
/// are kept together so a temporal tick cannot update one without the other.
/// </summary>
public sealed record CombatTemporalState
{
    public CombatTemporalState(
        EntityId entityId,
        CombatantResourceState resources,
        ResourceStatisticsContract resourceStatistics,
        decimal impactDebt,
        decimal debtCapacity,
        decimal debtDecayTimeSeconds,
        SimulationInstant lastProcessedAt,
        bool pressureReceivedSinceLastUpdate = false,
        long revision = 0)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A temporal combatant state requires a valid entity identifier.", nameof(entityId));
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(resourceStatistics);
        if (impactDebt < 0m || impactDebt > 1m)
            throw new ArgumentOutOfRangeException(nameof(impactDebt));
        if (debtCapacity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(debtCapacity));
        if (debtDecayTimeSeconds <= 0m)
            throw new ArgumentOutOfRangeException(nameof(debtDecayTimeSeconds));
        ArgumentOutOfRangeException.ThrowIfNegative(revision);

        EntityId = entityId;
        Resources = resources;
        ResourceStatistics = resourceStatistics;
        ImpactDebt = impactDebt;
        DebtCapacity = debtCapacity;
        DebtDecayTimeSeconds = debtDecayTimeSeconds;
        LastProcessedAt = lastProcessedAt;
        PressureReceivedSinceLastUpdate = pressureReceivedSinceLastUpdate;
        Revision = revision;
    }

    public EntityId EntityId { get; }
    public CombatantResourceState Resources { get; }
    public ResourceStatisticsContract ResourceStatistics { get; }
    public decimal ImpactDebt { get; }
    public decimal DebtCapacity { get; }
    public decimal DebtDecayTimeSeconds { get; }
    public SimulationInstant LastProcessedAt { get; }
    public bool PressureReceivedSinceLastUpdate { get; }
    public long Revision { get; }

    /// <summary>Creates the next immutable state after an already-resolved impact.</summary>
    public CombatTemporalState WithImpact(
        CombatantResourceState resources,
        decimal impactDebt,
        decimal posturePressureApplied) =>
        new(
            EntityId,
            resources,
            ResourceStatistics,
            impactDebt,
            DebtCapacity,
            DebtDecayTimeSeconds,
            LastProcessedAt,
            PressureReceivedSinceLastUpdate || posturePressureApplied > 0m,
            checked(Revision + 1));

    internal CombatTemporalState WithTemporalUpdate(
        CombatantResourceState resources,
        decimal impactDebt,
        SimulationInstant processedAt) =>
        new(
            EntityId,
            resources,
            ResourceStatistics,
            impactDebt,
            DebtCapacity,
            DebtDecayTimeSeconds,
            processedAt,
            false,
            checked(Revision + 1));
}
