using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class DerivedPostureRecoveryCalculatorTests
{
    [Fact]
    public void Adapter_converts_the_derived_percent_per_second_to_a_fraction()
    {
        var attributes = new CharacterAttributes(1, 1, 1, 1, 1, 1, 1, 1);
        var statistics = new DerivedStatisticsCalculator().Calculate(attributes);
        var resourceContract = new DerivedStatisticsContractFactory().Create(statistics).Resources;
        var state = new PlayerCombatResourceFactory().Create(
            resourceContract,
            new ResourceId("vitality"),
            new ResourceId("posture"));

        var result = new DerivedPostureRecoveryCalculator().Calculate(
            state, resourceContract, 1m, false);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            statistics.Get(DerivedStatisticId.PostureRecoveryRate) / 100m,
            result.Value.EffectiveRecoveryPercentPerSecond);
        Assert.InRange(result.Value.EffectiveRecoveryPercentPerSecond, 0.05m, 0.08m);
    }

    [Fact]
    public void Maximum_attributes_reach_eight_percent_base_recovery()
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var statistics = new DerivedStatisticsCalculator().Calculate(attributes);
        var resourceContract = new DerivedStatisticsContractFactory().Create(statistics).Resources;
        var state = new PlayerCombatResourceFactory().Create(
            resourceContract,
            new ResourceId("vitality"),
            new ResourceId("posture"));

        var result = new DerivedPostureRecoveryCalculator().Calculate(
            state, resourceContract, 1m, false);

        Assert.True(result.IsSuccess);
        Assert.Equal(0.08m, result.Value.EffectiveRecoveryPercentPerSecond);
        Assert.Equal(22m, result.Value.RecoveryAmount);
    }

    [Fact]
    public void Adapter_uses_total_vitality_across_all_bars_for_the_vitality_penalty()
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var statistics = new DerivedStatisticsCalculator().Calculate(attributes);
        var resourceContract = new DerivedStatisticsContractFactory().Create(statistics).Resources;
        var state = new CombatantResourceState(
            new VitalityTrack([
                new ResourcePool(new ResourceId("vitality-current"), 2000m, 5000m),
                new ResourcePool(new ResourceId("vitality-next"), 5000m, 5000m)
            ]),
            new ResourcePool(new ResourceId("posture"), 100m, 275m));

        var result = new DerivedPostureRecoveryCalculator().Calculate(
            state, resourceContract, 1m, false);

        Assert.True(result.IsSuccess);
        Assert.Equal(0.81m, result.Value.VitalityRecoveryMultiplier);
        Assert.Equal(0.0648m, result.Value.EffectiveRecoveryPercentPerSecond);
    }

    [Fact]
    public void Adapter_uses_ten_percent_of_derived_rate_while_under_pressure()
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var statistics = new DerivedStatisticsCalculator().Calculate(attributes);
        var resourceContract = new DerivedStatisticsContractFactory().Create(statistics).Resources;
        var state = new PlayerCombatResourceFactory().Create(
            resourceContract,
            new ResourceId("vitality"),
            new ResourceId("posture"));

        var result = new DerivedPostureRecoveryCalculator().Calculate(
            state, resourceContract, 1m, true);

        Assert.True(result.IsSuccess);
        Assert.Equal(0.008m, result.Value.EffectiveRecoveryPercentPerSecond);
        Assert.Equal(2.2m, result.Value.RecoveryAmount);
    }
}
