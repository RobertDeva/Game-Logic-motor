using MythicalExodus.Domain.Calculations;

namespace MythicalExodus.Domain.Statistics;

/// <summary>Version of the public contracts exposed to derived-statistics consumers.</summary>
public static class DerivedStatisticsContractVersion
{
    public const string V1 = "DerivedStatisticsConsumerContracts.V1";
}

/// <summary>Common version marker implemented by every subsystem contract.</summary>
public interface IDerivedStatisticsConsumerContract : ICalculationConsumerContract
{
}

/// <summary>Base type for immutable, subsystem-specific derived-statistics contracts.</summary>
public abstract record DerivedStatisticsConsumerContract : IDerivedStatisticsConsumerContract
{
    public string ContractVersion => DerivedStatisticsContractVersion.V1;
}

/// <summary>
/// Strongly typed numeric value. The marker type identifies the unit at compile time;
/// conversion between units must be explicit and performed by an adapter.
/// </summary>
public readonly record struct DerivedValue<TUnit>(decimal Value);

public readonly record struct VitalityPointsUnit;
public readonly record struct EnergyUnitsUnit;
public readonly record struct DefensePointsUnit;
public readonly record struct AbsorptionPercentUnit;
public readonly record struct ResistanceFractionUnit;
public readonly record struct PosturePointsUnit;
public readonly record struct PercentPerSecondUnit;
public readonly record struct StructuralIndexUnit;
public readonly record struct RatingPointsUnit;
public readonly record struct ResistanceRatingUnit;
public readonly record struct BuildUpRatingUnit;
public readonly record struct MetersPerSecondUnit;
public readonly record struct MetersUnit;
public readonly record struct MultiplierUnit;
public readonly record struct CapacityUnitsUnit;

/// <summary>
/// Resource and energy-capacity inputs. These values define maxima and base recovery;
/// they do not represent current resource values or imply passive regeneration.
/// </summary>
public sealed record ResourceStatisticsContract(
    DerivedValue<VitalityPointsUnit> MaximumVitality,
    DerivedValue<PosturePointsUnit> MaximumPosture,
    DerivedValue<PercentPerSecondUnit> PostureRecoveryRate,
    DerivedValue<EnergyUnitsUnit> MaximumAura,
    DerivedValue<EnergyUnitsUnit> MaximumMana,
    DerivedValue<EnergyUnitsUnit> MaximumPrana,
    DerivedValue<EnergyUnitsUnit> MaximumNaturalEnergy,
    DerivedValue<EnergyUnitsUnit> MaximumAstralPower,
    DerivedValue<EnergyUnitsUnit> MaximumAbyssalEnergy) : DerivedStatisticsConsumerContract;

/// <summary>Flat defense and absorption inputs for the defensive damage pipeline.</summary>
public sealed record DefenseStatisticsContract(
    DerivedValue<DefensePointsUnit> PhysicalDefense,
    DerivedValue<DefensePointsUnit> FireDefense,
    DerivedValue<DefensePointsUnit> IceDefense,
    DerivedValue<DefensePointsUnit> ElectricityDefense,
    DerivedValue<DefensePointsUnit> LightDefense,
    DerivedValue<DefensePointsUnit> DarknessDefense,
    DerivedValue<AbsorptionPercentUnit> PhysicalAbsorption,
    DerivedValue<AbsorptionPercentUnit> FireAbsorption,
    DerivedValue<AbsorptionPercentUnit> IceAbsorption,
    DerivedValue<AbsorptionPercentUnit> ElectricityAbsorption,
    DerivedValue<AbsorptionPercentUnit> LightAbsorption,
    DerivedValue<AbsorptionPercentUnit> DarknessAbsorption) : DerivedStatisticsConsumerContract;

/// <summary>Structural and rupture-related inputs for the impact-resonance pipeline.</summary>
public sealed record PostureResonanceStatisticsContract(
    DerivedValue<StructuralIndexUnit> PostureStability,
    DerivedValue<ResistanceFractionUnit> PostureBreakResistance,
    DerivedValue<RatingPointsUnit> PostureBreakPowerRating) : DerivedStatisticsConsumerContract;

/// <summary>Independent defensive resistance and offensive buildup ratings for altered states.</summary>
public sealed record AlteredStateStatisticsContract(
    DerivedValue<ResistanceRatingUnit> PoisonResistance,
    DerivedValue<ResistanceRatingUnit> BleedResistance,
    DerivedValue<ResistanceRatingUnit> FreezeResistance,
    DerivedValue<BuildUpRatingUnit> PoisonBuildUp,
    DerivedValue<BuildUpRatingUnit> BleedBuildUp,
    DerivedValue<BuildUpRatingUnit> FreezeBuildUp) : DerivedStatisticsConsumerContract;

/// <summary>Base movement and traversal inputs, before equipment-load penalties.</summary>
public sealed record MobilityStatisticsContract(
    DerivedValue<MetersPerSecondUnit> MovementSpeed,
    DerivedValue<MetersPerSecondUnit> RunningSpeed,
    DerivedValue<MetersPerSecondUnit> DodgeSpeed,
    DerivedValue<MetersUnit> DodgeDistance,
    DerivedValue<MetersPerSecondUnit> JumpSpeed,
    DerivedValue<MetersUnit> JumpHeight) : DerivedStatisticsConsumerContract;

/// <summary>Timing modifiers consumed by action timelines; they do not grant new cancel permissions.</summary>
public sealed record ActionTimingStatisticsContract(
    DerivedValue<MultiplierUnit> AttackSpeedMultiplier,
    DerivedValue<MultiplierUnit> ArtCastSpeedMultiplier,
    DerivedValue<MultiplierUnit> ActionRecoverySpeedMultiplier) : DerivedStatisticsConsumerContract;

/// <summary>Contextual offensive modifiers. Critical and counterattack values are not probabilities.</summary>
public sealed record OffensiveStatisticsContract(
    DerivedValue<MultiplierUnit> CriticalDamageMultiplier,
    DerivedValue<MultiplierUnit> CounterAttackMultiplier,
    DerivedValue<MultiplierUnit> AttackPrecisionMultiplier) : DerivedStatisticsConsumerContract;

/// <summary>Equipment category and total carrying-capacity limits.</summary>
public sealed record EquipmentCapacityStatisticsContract(
    DerivedValue<CapacityUnitsUnit> MaximumCarryCapacity,
    DerivedValue<CapacityUnitsUnit> WeaponCarryCapacity,
    DerivedValue<CapacityUnitsUnit> ArmorCarryCapacity,
    DerivedValue<CapacityUnitsUnit> AccessoryCarryCapacity) : DerivedStatisticsConsumerContract;

/// <summary>Combat-art power/cost and applied/received effect modifiers.</summary>
public sealed record ArtAndEffectStatisticsContract(
    DerivedValue<MultiplierUnit> ArtPowerMultiplier,
    DerivedValue<MultiplierUnit> ArtEnergyCostMultiplier,
    DerivedValue<MultiplierUnit> SpecialEffectPowerMultiplier,
    DerivedValue<MultiplierUnit> AppliedEffectDurationMultiplier,
    DerivedValue<MultiplierUnit> NegativeStatusDurationMultiplier) : DerivedStatisticsConsumerContract;

/// <summary>Discovery and gathering modifiers used by exploration/content resolution.</summary>
public sealed record ExplorationStatisticsContract(
    DerivedValue<MultiplierUnit> ItemDiscoveryMultiplier,
    DerivedValue<MultiplierUnit> MaterialDropChanceMultiplier,
    DerivedValue<MultiplierUnit> GatheringEfficiencyMultiplier) : DerivedStatisticsConsumerContract;

/// <summary>
/// Complete immutable set of contracts for the planned derived-statistics consumers.
/// Consumers should receive only the subsystem contract they require, not the entire set.
/// </summary>
public sealed record DerivedStatisticsContracts(
    string CalculatorVersion,
    ResourceStatisticsContract Resources,
    DefenseStatisticsContract Defense,
    PostureResonanceStatisticsContract Resonance,
    AlteredStateStatisticsContract AlteredStates,
    MobilityStatisticsContract Mobility,
    ActionTimingStatisticsContract ActionTiming,
    OffensiveStatisticsContract Offense,
    EquipmentCapacityStatisticsContract Equipment,
    ArtAndEffectStatisticsContract ArtsAndEffects,
    ExplorationStatisticsContract Exploration)
{
    public string ContractVersion => DerivedStatisticsContractVersion.V1;
}

/// <summary>
/// Projects the authoritative calculator snapshot into independently consumable,
/// strongly typed subsystem contracts. It validates every statistic identifier and unit.
/// </summary>
public sealed class DerivedStatisticsContractFactory
{
    public DerivedStatisticsContracts Create(ModifiedDerivedStatisticsSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var effectiveSnapshot = new DerivedStatisticsSnapshot(
            snapshot.BaseSnapshot.Values.Values.Select(baseValue =>
                new DerivedStatisticValue(
                    baseValue.Id,
                    baseValue.Unit,
                    baseValue.BaseValue,
                    snapshot[baseValue.Id].Value,
                    baseValue.Contributions)));
        return Create(effectiveSnapshot);
    }

    public DerivedStatisticsContracts Create(DerivedStatisticsSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return new DerivedStatisticsContracts(
            DerivedAttributeScalingCurveSet.Version,
            new ResourceStatisticsContract(
                Read<VitalityPointsUnit>(snapshot, DerivedStatisticId.MaximumVitality, DerivedStatisticUnit.VitalityPoints),
                Read<PosturePointsUnit>(snapshot, DerivedStatisticId.MaximumPosture, DerivedStatisticUnit.PosturePoints),
                Read<PercentPerSecondUnit>(snapshot, DerivedStatisticId.PostureRecoveryRate, DerivedStatisticUnit.PercentPerSecond),
                Read<EnergyUnitsUnit>(snapshot, DerivedStatisticId.MaximumAura, DerivedStatisticUnit.EnergyUnits),
                Read<EnergyUnitsUnit>(snapshot, DerivedStatisticId.MaximumMana, DerivedStatisticUnit.EnergyUnits),
                Read<EnergyUnitsUnit>(snapshot, DerivedStatisticId.MaximumPrana, DerivedStatisticUnit.EnergyUnits),
                Read<EnergyUnitsUnit>(snapshot, DerivedStatisticId.MaximumNaturalEnergy, DerivedStatisticUnit.EnergyUnits),
                Read<EnergyUnitsUnit>(snapshot, DerivedStatisticId.MaximumAstralPower, DerivedStatisticUnit.EnergyUnits),
                Read<EnergyUnitsUnit>(snapshot, DerivedStatisticId.MaximumAbyssalEnergy, DerivedStatisticUnit.EnergyUnits)),
            new DefenseStatisticsContract(
                Read<DefensePointsUnit>(snapshot, DerivedStatisticId.PhysicalDefense, DerivedStatisticUnit.DefensePoints),
                Read<DefensePointsUnit>(snapshot, DerivedStatisticId.FireDefense, DerivedStatisticUnit.DefensePoints),
                Read<DefensePointsUnit>(snapshot, DerivedStatisticId.IceDefense, DerivedStatisticUnit.DefensePoints),
                Read<DefensePointsUnit>(snapshot, DerivedStatisticId.ElectricityDefense, DerivedStatisticUnit.DefensePoints),
                Read<DefensePointsUnit>(snapshot, DerivedStatisticId.LightDefense, DerivedStatisticUnit.DefensePoints),
                Read<DefensePointsUnit>(snapshot, DerivedStatisticId.DarknessDefense, DerivedStatisticUnit.DefensePoints),
                Read<AbsorptionPercentUnit>(snapshot, DerivedStatisticId.PhysicalAbsorption, DerivedStatisticUnit.AbsorptionPercent),
                Read<AbsorptionPercentUnit>(snapshot, DerivedStatisticId.FireAbsorption, DerivedStatisticUnit.AbsorptionPercent),
                Read<AbsorptionPercentUnit>(snapshot, DerivedStatisticId.IceAbsorption, DerivedStatisticUnit.AbsorptionPercent),
                Read<AbsorptionPercentUnit>(snapshot, DerivedStatisticId.ElectricityAbsorption, DerivedStatisticUnit.AbsorptionPercent),
                Read<AbsorptionPercentUnit>(snapshot, DerivedStatisticId.LightAbsorption, DerivedStatisticUnit.AbsorptionPercent),
                Read<AbsorptionPercentUnit>(snapshot, DerivedStatisticId.DarknessAbsorption, DerivedStatisticUnit.AbsorptionPercent)),
            new PostureResonanceStatisticsContract(
                Read<StructuralIndexUnit>(snapshot, DerivedStatisticId.PostureStability, DerivedStatisticUnit.StructuralIndex),
                Read<ResistanceFractionUnit>(snapshot, DerivedStatisticId.PostureBreakResistance, DerivedStatisticUnit.ResistanceFraction),
                Read<RatingPointsUnit>(snapshot, DerivedStatisticId.PostureBreakPowerRating, DerivedStatisticUnit.RatingPoints)),
            new AlteredStateStatisticsContract(
                Read<ResistanceRatingUnit>(snapshot, DerivedStatisticId.PoisonResistance, DerivedStatisticUnit.ResistanceRating),
                Read<ResistanceRatingUnit>(snapshot, DerivedStatisticId.BleedResistance, DerivedStatisticUnit.ResistanceRating),
                Read<ResistanceRatingUnit>(snapshot, DerivedStatisticId.FreezeResistance, DerivedStatisticUnit.ResistanceRating),
                Read<BuildUpRatingUnit>(snapshot, DerivedStatisticId.PoisonBuildUp, DerivedStatisticUnit.BuildUpRating),
                Read<BuildUpRatingUnit>(snapshot, DerivedStatisticId.BleedBuildUp, DerivedStatisticUnit.BuildUpRating),
                Read<BuildUpRatingUnit>(snapshot, DerivedStatisticId.FreezeBuildUp, DerivedStatisticUnit.BuildUpRating)),
            new MobilityStatisticsContract(
                Read<MetersPerSecondUnit>(snapshot, DerivedStatisticId.MovementSpeed, DerivedStatisticUnit.MetersPerSecond),
                Read<MetersPerSecondUnit>(snapshot, DerivedStatisticId.RunningSpeed, DerivedStatisticUnit.MetersPerSecond),
                Read<MetersPerSecondUnit>(snapshot, DerivedStatisticId.DodgeSpeed, DerivedStatisticUnit.MetersPerSecond),
                Read<MetersUnit>(snapshot, DerivedStatisticId.DodgeDistance, DerivedStatisticUnit.Meters),
                Read<MetersPerSecondUnit>(snapshot, DerivedStatisticId.JumpSpeed, DerivedStatisticUnit.MetersPerSecond),
                Read<MetersUnit>(snapshot, DerivedStatisticId.JumpHeight, DerivedStatisticUnit.Meters)),
            new ActionTimingStatisticsContract(
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.AttackSpeedMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.ArtCastSpeedMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.ActionRecoverySpeedMultiplier, DerivedStatisticUnit.Multiplier)),
            new OffensiveStatisticsContract(
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.CriticalDamageMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.CounterAttackMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.AttackPrecisionMultiplier, DerivedStatisticUnit.Multiplier)),
            new EquipmentCapacityStatisticsContract(
                Read<CapacityUnitsUnit>(snapshot, DerivedStatisticId.MaximumCarryCapacity, DerivedStatisticUnit.CapacityUnits),
                Read<CapacityUnitsUnit>(snapshot, DerivedStatisticId.WeaponCarryCapacity, DerivedStatisticUnit.CapacityUnits),
                Read<CapacityUnitsUnit>(snapshot, DerivedStatisticId.ArmorCarryCapacity, DerivedStatisticUnit.CapacityUnits),
                Read<CapacityUnitsUnit>(snapshot, DerivedStatisticId.AccessoryCarryCapacity, DerivedStatisticUnit.CapacityUnits)),
            new ArtAndEffectStatisticsContract(
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.ArtPowerMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.ArtEnergyCostMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.SpecialEffectPowerMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.AppliedEffectDurationMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.NegativeStatusDurationMultiplier, DerivedStatisticUnit.Multiplier)),
            new ExplorationStatisticsContract(
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.ItemDiscoveryMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.MaterialDropChanceMultiplier, DerivedStatisticUnit.Multiplier),
                Read<MultiplierUnit>(snapshot, DerivedStatisticId.GatheringEfficiencyMultiplier, DerivedStatisticUnit.Multiplier)));
    }

    private static DerivedValue<TUnit> Read<TUnit>(
        DerivedStatisticsSnapshot snapshot,
        DerivedStatisticId id,
        DerivedStatisticUnit expectedUnit)
    {
        var statistic = snapshot[id];
        if (statistic.Unit != expectedUnit)
        {
            throw new ArgumentException(
                $"Statistic '{id}' must use unit '{expectedUnit}', but its snapshot declares '{statistic.Unit}'.",
                nameof(snapshot));
        }

        return new DerivedValue<TUnit>(statistic.Value);
    }
}
