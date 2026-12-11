using MythicalExodus.Domain.Progression;
namespace MythicalExodus.Domain.Tests.Progression;
public sealed class ProgressionCostCalculatorTests
{
    [Theory]
    [InlineData(2,673,606)]
    [InlineData(3,689,620)]
    [InlineData(4,706,635)]
    [InlineData(5,723,651)]
    [InlineData(6,740,666)]
    [InlineData(7,757,681)]
    [InlineData(8,775,698)]
    [InlineData(9,793,714)]
    [InlineData(10,811,730)]
    [InlineData(11,829,746)]
    [InlineData(12,847,762)]
    [InlineData(13,1039,935)]
    [InlineData(100,60265,54239)]
    [InlineData(225,405590,365031)]
    public void Cost_IsNinetyPercentOfOriginalRoundedPerLevel(int level,long original,long approved)
    {
        var calculator=new ProgressionCostCalculator();
        Assert.Equal(original,calculator.GetOriginalCostForTargetLevel(level));
        Assert.Equal(approved,calculator.GetCostForTargetLevel(level));
    }

    [Theory]
    [InlineData(50,236243)]
    [InlineData(100,1798131)]
    [InlineData(225,24405191)]
    [InlineData(752,1860383824)]
    [InlineData(753,1869701367)]
    public void CumulativeCost_MatchesApprovedSimulation(int level,long expected) =>
        Assert.Equal(expected,new ProgressionCostCalculator().GetCumulativeCostThroughLevel(level));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(754)]
    public void RejectsTargetLevelsOutsideGlobalRange(int level) =>
        Assert.Throws<ArgumentOutOfRangeException>(()=>new ProgressionCostCalculator().GetCostForTargetLevel(level));
}
