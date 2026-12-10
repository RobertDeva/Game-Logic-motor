using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class PosturePressureAndRecoveryTests
{
    [Fact]
    public void Pressure_uses_base_plus_scaling_then_multipliers_resistance_and_posture_factor()
    {
        var input = new PosturePressureInput(
            basePressure: 10m,
            scaledPressure: 5m,
            attackMultiplier: 1.2m,
            responseMultiplier: 1.5m,
            affinityMultiplier: 1.25m,
            postureResistance: 0.20m,
            postureMultiplier: 1.1m);

        var result = new PosturePressureCalculator().Calculate(input);

        Assert.True(result.IsSuccess);
        Assert.Equal(15m, result.Value.BaseAndScaledPressure);
        Assert.Equal(33.75m, result.Value.PressureBeforeResistance);
        Assert.Equal(27m, result.Value.PressureAfterResistance);
        Assert.Equal(29.7m, result.Value.FinalPressure);
    }

    [Fact]
    public void Full_posture_resistance_reduces_pressure_to_zero()
    {
        var result = new PosturePressureCalculator().Calculate(
            new PosturePressureInput(100m, 50m, postureResistance: 1m));

        Assert.Equal(0m, result.Value.FinalPressure);
    }

    [Fact]
    public void Pressure_input_rejects_resistance_outside_zero_to_one()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PosturePressureInput(10m, 0m, postureResistance: 1.01m));
    }

    [Theory]
    [InlineData(1.00, 1.00)]
    [InlineData(0.80, 1.00)]
    [InlineData(0.75, 0.90)]
    [InlineData(0.70, 0.81)]
    [InlineData(0.60, 0.6561)]
    [InlineData(0.00, 0.1853020188851841)]
    public void Vitality_curve_applies_compounded_ten_percent_penalty_every_five_points(
        double vitalityRatio,
        double expectedMultiplier)
    {
        var actual = PostureRecoveryVitalityCurve.Evaluate((decimal)vitalityRatio);

        Assert.InRange((double)actual, expectedMultiplier - 0.000000000001, expectedMultiplier + 0.000000000001);
    }

    [Fact]
    public void Recovery_at_five_percent_base_rate_is_five_percent_of_maximum_posture_per_second()
    {
        var result = new PostureRecoveryCalculator().Calculate(
            currentTotalVitality: 100m,
            maximumTotalVitality: 100m,
            maximumPosture: 200m,
            baseRecoveryPercentPerSecond: 0.05m,
            elapsedSeconds: 1m,
            pressureReceivedDuringInterval: false);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, result.Value.RecoveryAmount);
        Assert.Equal(0.05m, result.Value.EffectiveRecoveryPercentPerSecond);
    }

    [Fact]
    public void Improved_attribute_rate_can_reach_eight_percent_per_second()
    {
        var result = new PostureRecoveryCalculator().Calculate(
            currentTotalVitality: 100m,
            maximumTotalVitality: 100m,
            maximumPosture: 200m,
            baseRecoveryPercentPerSecond: 0.08m,
            elapsedSeconds: 1m,
            pressureReceivedDuringInterval: false);

        Assert.True(result.IsSuccess);
        Assert.Equal(16m, result.Value.RecoveryAmount);
    }

    [Fact]
    public void Recovery_under_pressure_is_ten_percent_of_the_normal_rate()
    {
        var result = new PostureRecoveryCalculator().Calculate(
            currentTotalVitality: 100m,
            maximumTotalVitality: 100m,
            maximumPosture: 200m,
            baseRecoveryPercentPerSecond: 0.05m,
            elapsedSeconds: 1m,
            pressureReceivedDuringInterval: true);

        Assert.True(result.IsSuccess);
        Assert.Equal(1.6m, result.Value.RecoveryAmount);
        Assert.Equal(0.008m, result.Value.EffectiveRecoveryPercentPerSecond);
    }

    [Fact]
    public void Improved_normal_recovery_proportionally_increases_under_pressure_rate()
    {
        var result = new PostureRecoveryCalculator().Calculate(
            currentTotalVitality: 100m,
            maximumTotalVitality: 100m,
            maximumPosture: 200m,
            baseRecoveryPercentPerSecond: 0.08m,
            elapsedSeconds: 1m,
            pressureReceivedDuringInterval: true);

        Assert.True(result.IsSuccess);
        Assert.Equal(1m, result.Value.RecoveryAmount);
        Assert.Equal(0.005m, result.Value.EffectiveRecoveryPercentPerSecond);
    }

    [Fact]
    public void Under_pressure_rate_uses_ten_percent_of_normal_rate_and_same_vitality_penalty()
    {
        var result = new PostureRecoveryCalculator().Calculate(
            currentTotalVitality: 75m,
            maximumTotalVitality: 100m,
            maximumPosture: 200m,
            baseRecoveryPercentPerSecond: 0.08m,
            elapsedSeconds: 1m,
            pressureReceivedDuringInterval: true);

        Assert.True(result.IsSuccess);
        Assert.Equal(0.90m, result.Value.VitalityRecoveryMultiplier);
        Assert.Equal(0.0072m, result.Value.EffectiveRecoveryPercentPerSecond);
        Assert.Equal(1.44m, result.Value.RecoveryAmount);
    }

    [Theory]
    [InlineData(0.05, 0.005)]
    [InlineData(0.06, 0.006)]
    [InlineData(0.07, 0.007)]
    [InlineData(0.08, 0.008)]
    public void Under_pressure_rate_is_ten_percent_of_each_normal_rate(
        double normalRate,
        double expectedPressureRate)
    {
        var result = new PostureRecoveryCalculator().Calculate(
            currentTotalVitality: 100m,
            maximumTotalVitality: 100m,
            maximumPosture: 100m,
            baseRecoveryPercentPerSecond: (decimal)normalRate,
            elapsedSeconds: 1m,
            pressureReceivedDuringInterval: true);

        Assert.True(result.IsSuccess);
        Assert.Equal((decimal)expectedPressureRate, result.Value.EffectiveRecoveryPercentPerSecond);
    }

    [Fact]
    public void Recovery_is_progressive_and_scales_with_elapsed_fraction_of_a_second()
    {
        var calculator = new PostureRecoveryCalculator();
        var halfSecond = calculator.Calculate(100m, 100m, 200m, 0.05m, 0.5m, false);
        var fullSecond = calculator.Calculate(100m, 100m, 200m, 0.05m, 1m, false);

        Assert.Equal(5m, halfSecond.Value.RecoveryAmount);
        Assert.Equal(10m, fullSecond.Value.RecoveryAmount);
    }

    [Fact]
    public void Recovery_is_slower_at_lower_vitality_using_the_approved_curve()
    {
        var calculator = new PostureRecoveryCalculator();

        var atEightyPercent = calculator.Calculate(80m, 100m, 200m, 0.05m, 1m, false);
        var at_seventy_five_percent = calculator.Calculate(75m, 100m, 200m, 0.05m, 1m, false);

        Assert.Equal(10m, atEightyPercent.Value.RecoveryAmount);
        Assert.Equal(9m, at_seventy_five_percent.Value.RecoveryAmount);
    }

    [Fact]
    public void Recovery_rate_rejects_values_outside_five_to_eight_percent()
    {
        var calculator = new PostureRecoveryCalculator();

        Assert.True(calculator.Calculate(100m, 100m, 100m, 0.049m, 1m, false).IsFailure);
        Assert.True(calculator.Calculate(100m, 100m, 100m, 0.081m, 1m, false).IsFailure);
    }

    [Fact]
    public void Recovery_calculation_rejects_invalid_vitality_posture_and_elapsed_time()
    {
        var calculator = new PostureRecoveryCalculator();

        Assert.True(calculator.Calculate(101m, 100m, 100m, 0.05m, 1m, false).IsFailure);
        Assert.True(calculator.Calculate(10m, 0m, 100m, 0.05m, 1m, false).IsFailure);
        Assert.True(calculator.Calculate(10m, 100m, 0m, 0.05m, 1m, false).IsFailure);
        Assert.True(calculator.Calculate(10m, 100m, 100m, 0.05m, -1m, false).IsFailure);
    }

    [Fact]
    public void Recovery_applier_reduces_posture_without_mutating_original_state()
    {
        var state = CreateCombatantState(postureCurrent: 30m);
        var result = new PostureRecoveryApplier().Apply(state, 12m);

        Assert.True(result.IsSuccess);
        Assert.Equal(18m, result.Value.State.Posture.Current);
        Assert.Equal(12m, result.Value.RecoveryApplied);
        Assert.Equal(30m, state.Posture.Current);
    }

    [Fact]
    public void Recovery_applier_never_reduces_posture_below_zero()
    {
        var state = CreateCombatantState(postureCurrent: 5m);
        var result = new PostureRecoveryApplier().Apply(state, 20m);

        Assert.True(result.IsSuccess);
        Assert.Equal(0m, result.Value.State.Posture.Current);
        Assert.Equal(5m, result.Value.RecoveryApplied);
    }

    private static CombatantResourceState CreateCombatantState(decimal postureCurrent) =>
        new(
            new VitalityTrack(new[] { new ResourcePool(new ResourceId("vitality"), 50m, 100m) }),
            new ResourcePool(new ResourceId("posture"), postureCurrent, 50m));
}
