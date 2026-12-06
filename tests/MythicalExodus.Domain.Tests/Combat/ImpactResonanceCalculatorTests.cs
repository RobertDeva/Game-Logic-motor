using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class ImpactResonanceCalculatorTests
{
    private static ImpactResonanceParameters Parameters() =>
        new(
            referencePhysicalDamage: 100m,
            referenceRupture: 10m,
            referenceStability: 20m,
            referencePosturePressure: 100m);

    private static ImpactRecipientProfile NeutralRecipient(decimal stability = 20m, decimal debt = 0m) =>
        new(
            derivedPostureStability: stability,
            impactDebt: debt,
            debtCapacity: 100m,
            debtDecayTimeSeconds: 2m);

    [Fact]
    public void Reference_impact_produces_reference_pressure()
    {
        var calculator = new ImpactResonanceCalculator(Parameters());

        var pressure = calculator.CalculateCollisionPressure(100m, 10m, 0m);

        Assert.InRange(pressure, 99.999999m, 100.000001m);
    }

    [Fact]
    public void Zero_physical_damage_produces_zero_collision_pressure()
    {
        var calculator = new ImpactResonanceCalculator(Parameters());

        var pressure = calculator.CalculateCollisionPressure(0m, 100m, 5m);

        Assert.Equal(0m, pressure);
    }

    [Fact]
    public void Increasing_derived_rupture_increases_collision_pressure()
    {
        var calculator = new ImpactResonanceCalculator(Parameters());

        var baseline = calculator.CalculateCollisionPressure(100m, 10m, 0m);
        var stronger = calculator.CalculateCollisionPressure(100m, 20m, 0m);

        Assert.True(stronger > baseline);
        Assert.True(stronger < baseline * 2m);
    }

    [Fact]
    public void Greater_posture_stability_reduces_received_pressure()
    {
        var calculator = new ImpactResonanceCalculator(Parameters());

        var baseline = calculator.ApplyStructuralResponse(100m, NeutralRecipient());
        var stronger = calculator.ApplyStructuralResponse(100m, NeutralRecipient(stability: 40m));
        var weaker = calculator.ApplyStructuralResponse(100m, NeutralRecipient(stability: 10m));

        Assert.InRange(baseline, 99.999999m, 100.000001m);
        Assert.True(stronger < baseline);
        Assert.True(weaker > baseline);
    }

    [Fact]
    public void Normal_block_assigns_all_pressure_to_defender()
    {
        var calculator = new ImpactResonanceCalculator(Parameters());
        var input = new ImpactResonanceInput(
            physicalDamageBeforeBlock: 100m,
            attackerDerivedRupture: 10m,
            attackSignatureLog: 0m,
            guardKind: ImpactGuardKind.NormalBlock,
            defender: NeutralRecipient());

        var result = calculator.Calculate(input);

        Assert.InRange(result.CollisionPressure, 99.999999m, 100.000001m);
        Assert.InRange(result.DefenderReceivedPressure, 99.999999m, 100.000001m);
        Assert.Equal(0m, result.AttackerAssignedPressure);
        Assert.Equal(0m, result.DiscardedPressure);
        Assert.Null(result.AttackerNewImpactDebt);
    }

    [Fact]
    public void Player_perfect_block_assigns_ten_percent_to_player_and_ninety_to_enemy()
    {
        var calculator = new ImpactResonanceCalculator(Parameters());
        var input = new ImpactResonanceInput(
            physicalDamageBeforeBlock: 100m,
            attackerDerivedRupture: 10m,
            attackSignatureLog: 0m,
            guardKind: ImpactGuardKind.PlayerPerfectBlock,
            defender: NeutralRecipient(),
            attacker: NeutralRecipient());

        var result = calculator.Calculate(input);

        Assert.InRange(result.DefenderReceivedPressure, 9.999999m, 10.000001m);
        Assert.InRange(result.AttackerReceivedPressure, 89.999999m, 90.000001m);
        Assert.Equal(0m, result.DiscardedPressure);
        Assert.NotNull(result.AttackerNewImpactDebt);
    }

    [Fact]
    public void Enemy_perfect_block_discards_ninety_percent_without_affecting_player()
    {
        var calculator = new ImpactResonanceCalculator(Parameters());
        var input = new ImpactResonanceInput(
            physicalDamageBeforeBlock: 100m,
            attackerDerivedRupture: 10m,
            attackSignatureLog: 0m,
            guardKind: ImpactGuardKind.EnemyPerfectBlock,
            defender: NeutralRecipient());

        var result = calculator.Calculate(input);

        Assert.InRange(result.DefenderReceivedPressure, 9.999999m, 10.000001m);
        Assert.Equal(0m, result.AttackerAssignedPressure);
        Assert.Equal(0m, result.AttackerReceivedPressure);
        Assert.InRange(result.DiscardedPressure, 89.999999m, 90.000001m);
        Assert.Null(result.AttackerNewImpactDebt);
    }

    [Fact]
    public void Impact_debt_increases_with_received_pressure_and_decays_over_time()
    {
        var debt = ImpactResonanceCalculator.AccumulateDebt(50m, 100m, 0m);
        var decayed = ImpactResonanceCalculator.DecayDebt(debt, 2m, 2m);

        Assert.True(debt > 0m);
        Assert.True(decayed > 0m);
        Assert.True(decayed < debt);
    }

    [Fact]
    public void Higher_existing_debt_reduces_effective_absorption()
    {
        var calculator = new ImpactResonanceCalculator(Parameters());

        var fresh = calculator.ApplyStructuralResponse(100m, NeutralRecipient(debt: 0m));
        var strained = calculator.ApplyStructuralResponse(100m, NeutralRecipient(debt: 0.8m));

        Assert.True(strained > fresh);
    }

    [Fact]
    public void Invalid_reference_scales_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ImpactResonanceParameters(0m, 10m, 20m, 100m));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ImpactResonanceParameters(100m, 10m, 20m, 100m, ruptureExponent: 0m));
    }

    [Fact]
    public void Direct_vitality_damage_converts_by_percentage_of_total_maximum_vitality()
    {
        var calculator = new VitalityPostureConversionCalculator();

        var pressure = calculator.Calculate(
            effectiveVitalityDamage: 500m,
            targetMaximumTotalVitality: 10_000m,
            targetMaximumPosture: 2_000m);

        Assert.Equal(100m, pressure);
    }

    [Fact]
    public void Direct_vitality_conversion_is_linear_by_percentage_and_not_damage_type()
    {
        var calculator = new VitalityPostureConversionCalculator();

        var physical = calculator.Calculate(250m, 10_000m, 2_000m);
        var elemental = calculator.Calculate(250m, 10_000m, 2_000m);

        Assert.Equal(physical, elemental);
        Assert.Equal(50m, physical);
    }

    [Fact]
    public void Direct_vitality_conversion_rejects_damage_above_total_maximum()
    {
        var calculator = new VitalityPostureConversionCalculator();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            calculator.Calculate(10_001m, 10_000m, 2_000m));
    }

    [Fact]
    public void Mixed_impact_composes_elemental_vitality_pressure_and_blocked_physical_pressure_once()
    {
        var composer = new CombatPosturePressureComposer();

        var result = composer.Compose(
            effectiveDirectVitalityDamage: 500m,
            targetMaximumTotalVitality: 10_000m,
            targetMaximumPosture: 2_000m,
            blockedPhysicalPressure: 75m);

        Assert.Equal(100m, result.DirectVitalityPressure);
        Assert.Equal(75m, result.BlockedPhysicalPressure);
        Assert.Equal(175m, result.TotalPressure);
    }

    [Fact]
    public void Pressure_composer_rejects_negative_block_pressure()
    {
        var composer = new CombatPosturePressureComposer();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            composer.Compose(0m, 10_000m, 2_000m, -1m));
    }
}
