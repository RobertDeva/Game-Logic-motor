using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Statistics;

public sealed class DerivedStatisticsCalculatorTests
{
    private readonly DerivedStatisticsCalculator _calculator = new();

    [Fact]
    public void DerivedCurve_IsNormalizedContinuousAndMonotonicAtEverySegmentBoundary()
    {
        var curve = DerivedAttributeScalingCurveSet.Version1;
        var expected = new Dictionary<int, decimal>
        {
            [0] = 0m,
            [10] = 10m / 45.4m,
            [30] = 25m / 45.4m,
            [60] = 38.5m / 45.4m,
            [80] = 43.5m / 45.4m,
            [99] = 1m
        };

        foreach (var pair in expected)
            Assert.Equal(pair.Value, curve.Evaluate(pair.Key));

        var previous = curve.Evaluate(0);
        for (var value = 1; value <= 99; value++)
        {
            var current = curve.Evaluate(value);
            Assert.True(current > previous, $"Curve must increase at attribute {value}.");
            previous = current;
        }
    }

    [Fact]
    public void MaximumAttributes_ReachEveryDeclaredMaximumWithoutOverflow()
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var stats = _calculator.Calculate(attributes);

        Assert.Equal(5000m, stats.Get(DerivedStatisticId.MaximumVitality));
        Assert.Equal(1250m, stats.Get(DerivedStatisticId.MaximumAura));
        Assert.Equal(1250m, stats.Get(DerivedStatisticId.MaximumMana));
        Assert.Equal(1250m, stats.Get(DerivedStatisticId.MaximumPrana));
        Assert.Equal(625m, stats.Get(DerivedStatisticId.MaximumNaturalEnergy));
        Assert.Equal(625m, stats.Get(DerivedStatisticId.MaximumAstralPower));
        Assert.Equal(625m, stats.Get(DerivedStatisticId.MaximumAbyssalEnergy));
        Assert.Equal(150m, stats.Get(DerivedStatisticId.PhysicalDefense));
        Assert.Equal(60m, stats.Get(DerivedStatisticId.FireDefense));
        Assert.Equal(30m, stats.Get(DerivedStatisticId.PhysicalAbsorption));
        Assert.Equal(30m, stats.Get(DerivedStatisticId.FireAbsorption));
        Assert.Equal(275m, stats.Get(DerivedStatisticId.MaximumPosture));
        Assert.Equal(8m, stats.Get(DerivedStatisticId.PostureRecoveryRate));
        Assert.Equal(200m, stats.Get(DerivedStatisticId.PostureStability));
        Assert.Equal(0.15m, stats.Get(DerivedStatisticId.PostureBreakResistance));
        Assert.Equal(275m, stats.Get(DerivedStatisticId.PostureBreakPowerRating));
        Assert.Equal(175m, stats.Get(DerivedStatisticId.PoisonResistance));
        Assert.Equal(175m, stats.Get(DerivedStatisticId.BleedResistance));
        Assert.Equal(175m, stats.Get(DerivedStatisticId.FreezeResistance));
        Assert.Equal(175m, stats.Get(DerivedStatisticId.PoisonBuildUp));
        Assert.Equal(175m, stats.Get(DerivedStatisticId.BleedBuildUp));
        Assert.Equal(175m, stats.Get(DerivedStatisticId.FreezeBuildUp));
        Assert.Equal(5m, stats.Get(DerivedStatisticId.MovementSpeed));
        Assert.Equal(8.125m, stats.Get(DerivedStatisticId.RunningSpeed));
        Assert.Equal(9.1m, stats.Get(DerivedStatisticId.DodgeSpeed));
        Assert.Equal(3.5m, stats.Get(DerivedStatisticId.DodgeDistance));
        Assert.Equal(5.94m, stats.Get(DerivedStatisticId.JumpSpeed));
        Assert.InRange(stats.Get(DerivedStatisticId.JumpHeight), 1.79m, 1.80m);
        Assert.Equal(1.5m, stats.Get(DerivedStatisticId.AttackSpeedMultiplier));
        Assert.Equal(1.5m, stats.Get(DerivedStatisticId.ArtCastSpeedMultiplier));
        Assert.Equal(1.5m, stats.Get(DerivedStatisticId.ActionRecoverySpeedMultiplier));
        Assert.Equal(2m, stats.Get(DerivedStatisticId.CriticalDamageMultiplier));
        Assert.Equal(2m, stats.Get(DerivedStatisticId.CounterAttackMultiplier));
        Assert.Equal(1.3m, stats.Get(DerivedStatisticId.AttackPrecisionMultiplier));
        Assert.Equal(150m, stats.Get(DerivedStatisticId.MaximumCarryCapacity));
        Assert.Equal(65m, stats.Get(DerivedStatisticId.WeaponCarryCapacity));
        Assert.Equal(70m, stats.Get(DerivedStatisticId.ArmorCarryCapacity));
        Assert.Equal(35m, stats.Get(DerivedStatisticId.AccessoryCarryCapacity));
        Assert.Equal(1.4m, stats.Get(DerivedStatisticId.ArtPowerMultiplier));
        Assert.Equal(0.8m, stats.Get(DerivedStatisticId.ArtEnergyCostMultiplier));
        Assert.Equal(1.5m, stats.Get(DerivedStatisticId.SpecialEffectPowerMultiplier));
        Assert.Equal(1.5m, stats.Get(DerivedStatisticId.AppliedEffectDurationMultiplier));
        Assert.Equal(0.8m, stats.Get(DerivedStatisticId.NegativeStatusDurationMultiplier));
        Assert.Equal(1.2m, stats.Get(DerivedStatisticId.ItemDiscoveryMultiplier));
        Assert.Equal(1.15m, stats.Get(DerivedStatisticId.MaterialDropChanceMultiplier));
        Assert.Equal(1.2m, stats.Get(DerivedStatisticId.GatheringEfficiencyMultiplier));
    }

    [Fact]
    public void Snapshot_ContainsEveryStatisticExactlyOnceAndKeepsUnits()
    {
        var attributes = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var stats = _calculator.Calculate(attributes);

        Assert.Equal(Enum.GetValues<DerivedStatisticId>().Length, stats.Values.Count);
        Assert.Equal(DerivedStatisticUnit.VitalityPoints, stats[DerivedStatisticId.MaximumVitality].Unit);
        Assert.Equal(DerivedStatisticUnit.PercentPerSecond, stats[DerivedStatisticId.PostureRecoveryRate].Unit);
        Assert.Equal(DerivedStatisticUnit.Meters, stats[DerivedStatisticId.DodgeDistance].Unit);
        Assert.Equal(DerivedStatisticUnit.Multiplier, stats[DerivedStatisticId.AttackSpeedMultiplier].Unit);
    }

    [Fact]
    public void VitalityMaximum_UsesVitalityAsPrincipalAndAllOtherAttributesAsSecondary()
    {
        var attributes = new CharacterAttributes(99, 1, 1, 1, 1, 1, 1, 1);
        var value = _calculator.Calculate(attributes)[DerivedStatisticId.MaximumVitality];

        Assert.Equal(8, value.Contributions.Count);
        Assert.Equal(AttributeInfluenceRole.Principal, value.Contributions.Single(item =>
            item.Attribute == CharacterAttribute.Vitality).Role);
        Assert.All(value.Contributions.Where(item => item.Attribute != CharacterAttribute.Vitality),
            item => Assert.Equal(AttributeInfluenceRole.Secondary, item.Role));
        Assert.True(value.Contributions.Single(item => item.Attribute == CharacterAttribute.Vitality).MaximumBudget >
                    value.Contributions.Where(item => item.Attribute != CharacterAttribute.Vitality)
                        .Sum(item => item.MaximumBudget));
    }

    [Fact]
    public void ChangingOneAttribute_OnlyChangesStatisticsThatDeclareItsInfluence()
    {
        var baseline = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var increasedStrength = baseline.Increase(CharacterAttribute.Strength, 1);
        var before = _calculator.Calculate(baseline);
        var after = _calculator.Calculate(increasedStrength);

        Assert.True(after.Get(DerivedStatisticId.MaximumVitality) > before.Get(DerivedStatisticId.MaximumVitality));
        Assert.True(after.Get(DerivedStatisticId.PhysicalDefense) > before.Get(DerivedStatisticId.PhysicalDefense));
        Assert.True(after.Get(DerivedStatisticId.MaximumAura) > before.Get(DerivedStatisticId.MaximumAura));
        Assert.True(after.Get(DerivedStatisticId.PostureStability) > before.Get(DerivedStatisticId.PostureStability));
        Assert.True(after.Get(DerivedStatisticId.PostureBreakResistance) > before.Get(DerivedStatisticId.PostureBreakResistance));
        Assert.True(after.Get(DerivedStatisticId.MaximumCarryCapacity) > before.Get(DerivedStatisticId.MaximumCarryCapacity));
        Assert.True(after.Get(DerivedStatisticId.WeaponCarryCapacity) > before.Get(DerivedStatisticId.WeaponCarryCapacity));
        Assert.True(after.Get(DerivedStatisticId.ArtPowerMultiplier) > before.Get(DerivedStatisticId.ArtPowerMultiplier));
        Assert.True(after.Get(DerivedStatisticId.AttackSpeedMultiplier) > before.Get(DerivedStatisticId.AttackSpeedMultiplier));
        Assert.True(after.Get(DerivedStatisticId.ItemDiscoveryMultiplier) > before.Get(DerivedStatisticId.ItemDiscoveryMultiplier));
        Assert.True(after.Get(DerivedStatisticId.MaterialDropChanceMultiplier) > before.Get(DerivedStatisticId.MaterialDropChanceMultiplier));
        Assert.True(after.Get(DerivedStatisticId.GatheringEfficiencyMultiplier) > before.Get(DerivedStatisticId.GatheringEfficiencyMultiplier));
        Assert.Equal(before.Get(DerivedStatisticId.DodgeSpeed), after.Get(DerivedStatisticId.DodgeSpeed));

        Assert.Equal(before.Get(DerivedStatisticId.MaximumMana), after.Get(DerivedStatisticId.MaximumMana));
        Assert.Equal(before.Get(DerivedStatisticId.MaximumPrana), after.Get(DerivedStatisticId.MaximumPrana));
        Assert.Equal(before.Get(DerivedStatisticId.MovementSpeed), after.Get(DerivedStatisticId.MovementSpeed));
        Assert.Equal(before.Get(DerivedStatisticId.DodgeDistance), after.Get(DerivedStatisticId.DodgeDistance));
    }

    [Fact]
    public void Rupture_ContributesToDodgeSpeedAndDistanceButNotOrdinaryMovementSpeed()
    {
        var baseline = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var increased = baseline.Increase(CharacterAttribute.Rupture, 1);
        var before = _calculator.Calculate(baseline);
        var after = _calculator.Calculate(increased);

        Assert.True(after.Get(DerivedStatisticId.DodgeSpeed) > before.Get(DerivedStatisticId.DodgeSpeed));
        Assert.True(after.Get(DerivedStatisticId.DodgeDistance) > before.Get(DerivedStatisticId.DodgeDistance));
        Assert.Equal(before.Get(DerivedStatisticId.MovementSpeed), after.Get(DerivedStatisticId.MovementSpeed));
        Assert.Equal(before.Get(DerivedStatisticId.RunningSpeed), after.Get(DerivedStatisticId.RunningSpeed));
    }

    [Fact]
    public void PlayerClassStartingDistributions_ProduceDistinctValidSnapshots()
    {
        var snapshots = Enum.GetValues<PlayerClass>()
            .Select(playerClass => _calculator.Calculate(PlayerClassDefaults.GetInitialAttributes(playerClass)))
            .ToArray();

        Assert.Equal(Enum.GetValues<PlayerClass>().Length, snapshots.Length);
        Assert.Equal(snapshots.Length, snapshots.Select(snapshot =>
            snapshot.Get(DerivedStatisticId.MaximumVitality)).Distinct().Count());

        foreach (var snapshot in snapshots)
        {
            Assert.InRange(snapshot.Get(DerivedStatisticId.MaximumVitality), 500m, 5000m);
            Assert.InRange(snapshot.Get(DerivedStatisticId.PostureRecoveryRate), 5m, 8m);
            Assert.InRange(snapshot.Get(DerivedStatisticId.MaximumCarryCapacity), 60m, 150m);
        }
    }

    [Fact]
    public void AllDerivedValues_AreFiniteAndWithinThePolicyRangesAcrossDeterministicSweep()
    {
        var random = new Random(20261209);
        for (var sample = 0; sample < 2000; sample++)
        {
            var attributes = new CharacterAttributes(
                random.Next(1, 100), random.Next(1, 100),
                random.Next(1, 100), random.Next(1, 100),
                random.Next(1, 100), random.Next(1, 100),
                random.Next(1, 100), random.Next(1, 100));
            var snapshot = _calculator.Calculate(attributes);

            Assert.Equal(Enum.GetValues<DerivedStatisticId>().Length, snapshot.Values.Count);
            Assert.InRange(snapshot.Get(DerivedStatisticId.MaximumVitality), 500m, 5000m);
            Assert.InRange(snapshot.Get(DerivedStatisticId.PostureRecoveryRate), 5m, 8m);
            Assert.InRange(snapshot.Get(DerivedStatisticId.PostureBreakResistance), 0m, 0.15m);
            Assert.InRange(snapshot.Get(DerivedStatisticId.MaximumCarryCapacity), 60m, 150m);
            Assert.InRange(snapshot.Get(DerivedStatisticId.ArtEnergyCostMultiplier), 0.8m, 1m);
            Assert.InRange(snapshot.Get(DerivedStatisticId.NegativeStatusDurationMultiplier), 0.8m, 1m);

            Assert.All(snapshot.Values.Values, value =>
            {
                Assert.True(value.Value >= 0m, $"{value.Id} must be non-negative.");
                Assert.NotEqual(decimal.MinValue, value.Value);
                Assert.NotEqual(decimal.MaxValue, value.Value);
            });
        }
    }
}
