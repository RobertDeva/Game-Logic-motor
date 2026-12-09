using MythicalExodus.Domain.Calculations;

namespace MythicalExodus.Domain.Combat;

public sealed record VitalityPostureConversionInput(
    decimal EffectiveVitalityDamage,
    decimal TargetMaximumTotalVitality,
    decimal TargetMaximumPosture);

/// <summary>
/// Converts effective direct Vitality damage into proportional Posture pressure.
/// Damage nature is deliberately absent: all direct damage channels use the same rule.
/// Periodic damage must opt in explicitly and must not call this calculator by default.
/// </summary>
public sealed class VitalityPostureConversionCalculator : ICalculationModule<VitalityPostureConversionInput, decimal>
{
    public decimal Calculate(VitalityPostureConversionInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return Calculate(input.EffectiveVitalityDamage, input.TargetMaximumTotalVitality, input.TargetMaximumPosture);
    }

    public decimal Calculate(
        decimal effectiveVitalityDamage,
        decimal targetMaximumTotalVitality,
        decimal targetMaximumPosture)
    {
        if (effectiveVitalityDamage < 0m)
            throw new ArgumentOutOfRangeException(nameof(effectiveVitalityDamage));
        if (targetMaximumTotalVitality <= 0m)
            throw new ArgumentOutOfRangeException(nameof(targetMaximumTotalVitality));
        if (targetMaximumPosture <= 0m)
            throw new ArgumentOutOfRangeException(nameof(targetMaximumPosture));
        if (effectiveVitalityDamage > targetMaximumTotalVitality)
            throw new ArgumentOutOfRangeException(
                nameof(effectiveVitalityDamage),
                "Effective direct damage cannot exceed the target's total maximum Vitality.");

        return targetMaximumPosture * (effectiveVitalityDamage / targetMaximumTotalVitality);
    }
}
