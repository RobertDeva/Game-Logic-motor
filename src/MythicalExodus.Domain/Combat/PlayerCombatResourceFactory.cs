using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Creates the player's initial combat resource state from the authoritative
/// derived-statistics snapshot. Enemy and boss vitality profiles remain independent.
/// </summary>
public sealed class PlayerCombatResourceFactory
{
    public CombatantResourceState Create(
        DerivedStatisticsSnapshot statistics,
        ResourceId vitalityId,
        ResourceId postureId)
    {
        ArgumentNullException.ThrowIfNull(statistics);

        var maximumVitality = statistics.Get(DerivedStatisticId.MaximumVitality);
        var maximumPosture = statistics.Get(DerivedStatisticId.MaximumPosture);

        if (maximumVitality <= 0m)
            throw new ArgumentOutOfRangeException(nameof(statistics),
                "Derived maximum Vitality must be greater than zero.");
        if (maximumPosture <= 0m)
            throw new ArgumentOutOfRangeException(nameof(statistics),
                "Derived maximum Posture must be greater than zero.");

        var vitality = new VitalityTrack([
            new ResourcePool(vitalityId, maximumVitality, maximumVitality)
        ]);
        var posture = new ResourcePool(postureId, maximumPosture, maximumPosture);

        return new CombatantResourceState(vitality, posture);
    }
}
