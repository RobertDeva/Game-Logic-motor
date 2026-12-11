using MythicalExodus.Domain.Calculations;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Statistics;

public sealed class DerivedStatisticsDependencyGraphTests
{
    [Fact]
    public void StrengthChange_UsesCalculatorContributionTraceForInvalidation()
    {
        var attributes = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var graph = DerivedStatisticsDependencyGraph.Create(snapshot);

        var affected = graph.GetAffectedOutputs([
            DerivedStatisticsDependencyGraph.AttributeNode(CharacterAttribute.Strength)
        ]);

        Assert.Contains(DerivedStatisticsDependencyGraph.StatisticNode(DerivedStatisticId.MaximumVitality), affected);
        Assert.Contains(DerivedStatisticsDependencyGraph.StatisticNode(DerivedStatisticId.MaximumAura), affected);
        Assert.DoesNotContain(DerivedStatisticsDependencyGraph.StatisticNode(DerivedStatisticId.MaximumMana), affected);
    }

    [Fact]
    public void JumpSpeedChange_TransitivelyInvalidatesJumpHeight()
    {
        var attributes = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var graph = DerivedStatisticsDependencyGraph.Create(snapshot);

        var affected = graph.GetAffectedOutputs([
            DerivedStatisticsDependencyGraph.StatisticNode(DerivedStatisticId.JumpSpeed)
        ]);

        Assert.Contains(DerivedStatisticsDependencyGraph.StatisticNode(DerivedStatisticId.JumpHeight), affected);
    }

    [Fact]
    public void Graph_ContainsAllDerivedStatistics()
    {
        var attributes = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var graph = DerivedStatisticsDependencyGraph.Create(snapshot);

        Assert.Equal(Enum.GetValues<DerivedStatisticId>().Length, graph.Outputs.Count);
    }
    [Fact]
    public void BasicEnergyChange_TransitivelyInvalidatesOnlyDependentFusedEnergies()
    {
        var attributes = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var graph = DerivedStatisticsDependencyGraph.Create(snapshot);

        var affected = graph.GetAffectedOutputs([
            DerivedStatisticsDependencyGraph.AttributeNode(CharacterAttribute.Strength)
        ]);

        Assert.Contains(DerivedStatisticsDependencyGraph.StatisticNode(DerivedStatisticId.MaximumAura), affected);
        Assert.Contains(DerivedStatisticsDependencyGraph.StatisticNode(DerivedStatisticId.MaximumNaturalEnergy), affected);
        Assert.Contains(DerivedStatisticsDependencyGraph.StatisticNode(DerivedStatisticId.MaximumAbyssalEnergy), affected);
        Assert.DoesNotContain(DerivedStatisticsDependencyGraph.StatisticNode(DerivedStatisticId.MaximumAstralPower), affected);
    }

}
