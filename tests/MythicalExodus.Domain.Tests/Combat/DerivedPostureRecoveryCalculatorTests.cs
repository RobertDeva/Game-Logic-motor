using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class DerivedPostureRecoveryCalculatorTests
{
    [Theory]
    [InlineData(1, 0.05)]
    [InlineData(99, 0.08)]
    public void Adapter_converts_derived_percent_per_second_to_recovery_fraction(
        int attributeValue,
        double expectedFraction)
    {
        var attributes = new CharacterAttributes(
            attributeValue, attributeValue, attributeValue, attributeValue,
            attributeValue, attributeValue, attributeValue, attributeValue);
        var statistics = new DerivedStatisticsCalculator().Calculate(attributes);
        var state = new PlayerCombatResourceFactory().Create(
            statistics,
            new ResourceId("vitality"),
            new ResourceId("posture"));

        var result = new DerivedPostureRecoveryCalculator().Calculate(
            state,
            statistics,
            elapsedSeconds: 1m,
            pressureReceivedDuringInterval: false);

        Assert.True(result.IsSuccess);
        Assert.Equal((decimal)expectedFraction, result.Value.EffectiveRecoveryPercentPerSecond);
        Assert.Equal(state.Posture.Maximum * (decimal)expectedFraction, result.Value.RecoveryAmount);
    }

    [Fact]
    public void Adapter_uses_total_vitality_across_all_bars_for_the_vitality_penalty()
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var statistics = new DerivedStatisticsCalculator().Calculate(attributes);
        var state = new CombatantResourceState(
            new VitalityTrack([
                new ResourcePool(new ResourceId("vitality-current"), 4000m, 5000m),
                new ResourcePool(new ResourceId("vitality-next"), 5000m, 5000m)
            ]),
            new ResourcePool(new ResourceId("posture"), 100m, 275m));

        var result = new DerivedPostureRecoveryCalculator().Calculate(
            state, statistics, 1m, false);

        Assert.True(result.IsSuccess);
        Assert.Equal(0.90m, result.Value.VitalityRecoveryMultiplier);
        Assert.Equal(0.072m, result.Value.EffectiveRecoveryPercentPerSecond);
    }

    [Fact]
    public void Adapter_keeps_recovery_at_ten_percent_while_under_pressure()
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var statistics = new DerivedStatisticsCalculator().Calculate(attributes);
        var state = new PlayerCombatResourceFactory().Create(
            statistics,
            new ResourceId("vitality"),
            new ResourceId("posture"));

        var result = new DerivedPostureRecoveryCalculator().Calculate(
            state, statistics, 1m, true);

        Assert.True(result.IsSuccess);
        Assert.Equal(0.008m, result.Value.EffectiveRecoveryPercentPerSecond);
    }
}
