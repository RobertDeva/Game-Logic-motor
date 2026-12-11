using MythicalExodus.Domain.Calculations;
using MythicalExodus.Domain.Characters;

namespace MythicalExodus.Domain.Statistics;

/// <summary>
/// Builds invalidation metadata from the calculator's actual contribution trace.
/// Formula ownership remains in DerivedStatisticsCalculator.
/// </summary>
public static class DerivedStatisticsDependencyGraph
{
    public static DerivedDependencyGraph Create(DerivedStatisticsSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var rules = snapshot.Values.Values
            .Where(value => CalculationPrerequisites(value.Id).Count == 0)
            .OrderBy(value => value.Id)
            .Select(value => new DerivedDependencyRule(
                StatisticNode(value.Id),
                value.Contributions.Select(contribution => AttributeNode(contribution.Attribute))))
            .ToList();

        foreach (var value in snapshot.Values.Values.Where(value => CalculationPrerequisites(value.Id).Count > 0))
        {
            rules.Add(new DerivedDependencyRule(
                StatisticNode(value.Id),
                CalculationPrerequisites(value.Id).Select(StatisticNode)));
        }

        return new DerivedDependencyGraph(rules);
    }

    public static IReadOnlyList<DerivedStatisticId> CalculationPrerequisites(DerivedStatisticId statistic) =>
        statistic switch
        {
            DerivedStatisticId.MaximumNaturalEnergy =>
                Array.AsReadOnly(new[] { DerivedStatisticId.MaximumAura, DerivedStatisticId.MaximumMana }),
            DerivedStatisticId.MaximumAstralPower =>
                Array.AsReadOnly(new[] { DerivedStatisticId.MaximumMana, DerivedStatisticId.MaximumPrana }),
            DerivedStatisticId.MaximumAbyssalEnergy =>
                Array.AsReadOnly(new[] { DerivedStatisticId.MaximumPrana, DerivedStatisticId.MaximumAura }),
            DerivedStatisticId.JumpHeight =>
                Array.AsReadOnly(new[] { DerivedStatisticId.JumpSpeed }),
            _ => Array.Empty<DerivedStatisticId>()
        };

    public static DependencyNodeId AttributeNode(CharacterAttribute attribute)
    {
        if (!Enum.IsDefined(attribute))
            throw new ArgumentOutOfRangeException(nameof(attribute));
        return new DependencyNodeId($"attribute:{attribute}");
    }

    public static DependencyNodeId StatisticNode(DerivedStatisticId statistic)
    {
        if (!Enum.IsDefined(statistic))
            throw new ArgumentOutOfRangeException(nameof(statistic));
        return new DependencyNodeId($"derived-statistic:{statistic}");
    }
}
