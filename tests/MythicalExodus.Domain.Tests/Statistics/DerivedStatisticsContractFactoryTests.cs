using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Statistics;

public sealed class DerivedStatisticsContractFactoryTests
{
    private readonly DerivedStatisticsCalculator _calculator = new();
    private readonly DerivedStatisticsContractFactory _factory = new();

    [Fact]
    public void Create_ProjectsAllFiftyFourStatisticsIntoSubsystemContracts()
    {
        var snapshot = _calculator.Calculate(new CharacterAttributes(45, 52, 61, 38, 47, 56, 63, 72));

        var contracts = _factory.Create(snapshot);

        Assert.Equal(DerivedStatisticsContractVersion.V1, contracts.ContractVersion);
        Assert.Equal(DerivedAttributeScalingCurveSet.Version, contracts.CalculatorVersion);

        var checkedIds = new List<DerivedStatisticId>();
        void Check<TUnit>(DerivedValue<TUnit> value, DerivedStatisticId id)
        {
            Assert.Equal(snapshot.Get(id), value.Value);
            checkedIds.Add(id);
        }

        Check(contracts.Resources.MaximumVitality, DerivedStatisticId.MaximumVitality);
        Check(contracts.Resources.MaximumPosture, DerivedStatisticId.MaximumPosture);
        Check(contracts.Resources.PostureRecoveryRate, DerivedStatisticId.PostureRecoveryRate);
        Check(contracts.Resources.MaximumAura, DerivedStatisticId.MaximumAura);
        Check(contracts.Resources.MaximumMana, DerivedStatisticId.MaximumMana);
        Check(contracts.Resources.MaximumPrana, DerivedStatisticId.MaximumPrana);
        Check(contracts.Resources.MaximumNaturalEnergy, DerivedStatisticId.MaximumNaturalEnergy);
        Check(contracts.Resources.MaximumAstralPower, DerivedStatisticId.MaximumAstralPower);
        Check(contracts.Resources.MaximumAbyssalEnergy, DerivedStatisticId.MaximumAbyssalEnergy);

        Check(contracts.Defense.PhysicalDefense, DerivedStatisticId.PhysicalDefense);
        Check(contracts.Defense.FireDefense, DerivedStatisticId.FireDefense);
        Check(contracts.Defense.IceDefense, DerivedStatisticId.IceDefense);
        Check(contracts.Defense.ElectricityDefense, DerivedStatisticId.ElectricityDefense);
        Check(contracts.Defense.LightDefense, DerivedStatisticId.LightDefense);
        Check(contracts.Defense.DarknessDefense, DerivedStatisticId.DarknessDefense);
        Check(contracts.Defense.PhysicalAbsorption, DerivedStatisticId.PhysicalAbsorption);
        Check(contracts.Defense.FireAbsorption, DerivedStatisticId.FireAbsorption);
        Check(contracts.Defense.IceAbsorption, DerivedStatisticId.IceAbsorption);
        Check(contracts.Defense.ElectricityAbsorption, DerivedStatisticId.ElectricityAbsorption);
        Check(contracts.Defense.LightAbsorption, DerivedStatisticId.LightAbsorption);
        Check(contracts.Defense.DarknessAbsorption, DerivedStatisticId.DarknessAbsorption);

        Check(contracts.Resonance.PostureStability, DerivedStatisticId.PostureStability);
        Check(contracts.Resonance.PostureBreakResistance, DerivedStatisticId.PostureBreakResistance);
        Check(contracts.Resonance.PostureBreakPowerRating, DerivedStatisticId.PostureBreakPowerRating);

        Check(contracts.AlteredStates.PoisonResistance, DerivedStatisticId.PoisonResistance);
        Check(contracts.AlteredStates.BleedResistance, DerivedStatisticId.BleedResistance);
        Check(contracts.AlteredStates.FreezeResistance, DerivedStatisticId.FreezeResistance);
        Check(contracts.AlteredStates.PoisonBuildUp, DerivedStatisticId.PoisonBuildUp);
        Check(contracts.AlteredStates.BleedBuildUp, DerivedStatisticId.BleedBuildUp);
        Check(contracts.AlteredStates.FreezeBuildUp, DerivedStatisticId.FreezeBuildUp);

        Check(contracts.Mobility.MovementSpeed, DerivedStatisticId.MovementSpeed);
        Check(contracts.Mobility.RunningSpeed, DerivedStatisticId.RunningSpeed);
        Check(contracts.Mobility.DodgeSpeed, DerivedStatisticId.DodgeSpeed);
        Check(contracts.Mobility.DodgeDistance, DerivedStatisticId.DodgeDistance);
        Check(contracts.Mobility.JumpSpeed, DerivedStatisticId.JumpSpeed);
        Check(contracts.Mobility.JumpHeight, DerivedStatisticId.JumpHeight);

        Check(contracts.ActionTiming.AttackSpeedMultiplier, DerivedStatisticId.AttackSpeedMultiplier);
        Check(contracts.ActionTiming.ArtCastSpeedMultiplier, DerivedStatisticId.ArtCastSpeedMultiplier);
        Check(contracts.ActionTiming.ActionRecoverySpeedMultiplier, DerivedStatisticId.ActionRecoverySpeedMultiplier);

        Check(contracts.Offense.CriticalDamageMultiplier, DerivedStatisticId.CriticalDamageMultiplier);
        Check(contracts.Offense.CounterAttackMultiplier, DerivedStatisticId.CounterAttackMultiplier);
        Check(contracts.Offense.AttackPrecisionMultiplier, DerivedStatisticId.AttackPrecisionMultiplier);

        Check(contracts.Equipment.MaximumCarryCapacity, DerivedStatisticId.MaximumCarryCapacity);
        Check(contracts.Equipment.WeaponCarryCapacity, DerivedStatisticId.WeaponCarryCapacity);
        Check(contracts.Equipment.ArmorCarryCapacity, DerivedStatisticId.ArmorCarryCapacity);
        Check(contracts.Equipment.AccessoryCarryCapacity, DerivedStatisticId.AccessoryCarryCapacity);

        Check(contracts.ArtsAndEffects.ArtPowerMultiplier, DerivedStatisticId.ArtPowerMultiplier);
        Check(contracts.ArtsAndEffects.ArtEnergyCostMultiplier, DerivedStatisticId.ArtEnergyCostMultiplier);
        Check(contracts.ArtsAndEffects.SpecialEffectPowerMultiplier, DerivedStatisticId.SpecialEffectPowerMultiplier);
        Check(contracts.ArtsAndEffects.AppliedEffectDurationMultiplier, DerivedStatisticId.AppliedEffectDurationMultiplier);
        Check(contracts.ArtsAndEffects.NegativeStatusDurationMultiplier, DerivedStatisticId.NegativeStatusDurationMultiplier);

        Check(contracts.Exploration.ItemDiscoveryMultiplier, DerivedStatisticId.ItemDiscoveryMultiplier);
        Check(contracts.Exploration.MaterialDropChanceMultiplier, DerivedStatisticId.MaterialDropChanceMultiplier);
        Check(contracts.Exploration.GatheringEfficiencyMultiplier, DerivedStatisticId.GatheringEfficiencyMultiplier);

        Assert.Equal(54, checkedIds.Count);
        Assert.Equal(Enum.GetValues<DerivedStatisticId>().Length, checkedIds.Distinct().Count());
    }

    [Fact]
    public void Create_RejectsSnapshotWhenAStatisticDeclaresTheWrongUnit()
    {
        var validSnapshot = _calculator.Calculate(new CharacterAttributes(40, 40, 40, 40, 40, 40, 40, 40));
        var invalidValues = validSnapshot.Values.Values
            .Select(value => value.Id == DerivedStatisticId.PostureRecoveryRate
                ? new DerivedStatisticValue(value.Id, DerivedStatisticUnit.Multiplier, value.BaseValue, value.Value)
                : value)
            .ToArray();
        var invalidSnapshot = new DerivedStatisticsSnapshot(invalidValues);

        var exception = Assert.Throws<ArgumentException>(() => _factory.Create(invalidSnapshot));

        Assert.Contains(nameof(DerivedStatisticId.PostureRecoveryRate), exception.Message);
        Assert.Contains(nameof(DerivedStatisticUnit.PercentPerSecond), exception.Message);
    }

    [Fact]
    public void Create_RejectsNullSnapshot()
    {
        Assert.Throws<ArgumentNullException>(() => _factory.Create(null!));
    }
}
