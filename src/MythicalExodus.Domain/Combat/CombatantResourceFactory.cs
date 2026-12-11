using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Creates the initial Vitality and Posture resources for any combatant.
/// Player defaults come from derived statistics; enemy and boss Vitality bars
/// may be supplied by encounter/content profiles without changing their count.
/// </summary>
public sealed class CombatantResourceFactory
{
    public CombatantResourceState Create(
        EntityId entityId,
        ResourceStatisticsContract statistics,
        IEnumerable<decimal>? vitalityBarMaximums = null,
        decimal? postureMaximum = null)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A valid entity identifier is required.", nameof(entityId));
        ArgumentNullException.ThrowIfNull(statistics);

        var barMaximums = vitalityBarMaximums?.ToArray()
            ?? [statistics.MaximumVitality.Value];

        if (barMaximums.Length == 0)
            throw new ArgumentException("A combatant must start with at least one Vitality bar.", nameof(vitalityBarMaximums));

        for (var index = 0; index < barMaximums.Length; index++)
        {
            if (barMaximums[index] <= 0m)
                throw new ArgumentOutOfRangeException(nameof(vitalityBarMaximums),
                    "Every initial Vitality bar must have a positive maximum.");
        }

        var resolvedPostureMaximum = postureMaximum ?? statistics.MaximumPosture.Value;
        if (resolvedPostureMaximum <= 0m)
            throw new ArgumentOutOfRangeException(nameof(postureMaximum),
                "Derived or configured maximum Posture must be greater than zero.");

        var prefix = $"combatant-{entityId}";
        var vitality = new VitalityTrack(barMaximums.Select((maximum, index) =>
            new ResourcePool(
                new ResourceId($"{prefix}-vitality-{index + 1}"),
                maximum,
                maximum)));

        var posture = new ResourcePool(
            new ResourceId($"{prefix}-posture"),
            resolvedPostureMaximum,
            resolvedPostureMaximum);

        return new CombatantResourceState(vitality, posture);
    }
}
