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
            .Where(value => value.Id != DerivedStatisticId.JumpHeight)
            .OrderBy(value => value.Id)
            .Select(value => new DerivedDependencyRule(
                StatisticNode(value.Id),
                value.Contributions.Select(contribution => AttributeNode(contribution.Attribute))))
            .ToList();

        // JumpHeight is calculated from JumpSpeed rather than directly from an attribute.
        rules.Add(new DerivedDependencyRule(
            StatisticNode(DerivedStatisticId.JumpHeight),
            [StatisticNode(DerivedStatisticId.JumpSpeed)]));

        return new DerivedDependencyGraph(rules);
    }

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
