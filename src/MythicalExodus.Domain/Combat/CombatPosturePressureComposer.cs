namespace MythicalExodus.Domain.Combat;

/// <summary>Separate pressure contributions for a resolved combat impact.</summary>
public sealed record CombatPosturePressureBreakdown(
    decimal DirectVitalityPressure,
    decimal BlockedPhysicalPressure)
{
    public decimal TotalPressure => DirectVitalityPressure + BlockedPhysicalPressure;
}

/// <summary>
/// Composes independent pressure channels for a single event. The direct-damage input
/// must contain only damage that actually reached Vitality; blocked physical damage belongs
/// exclusively in the blocked-physical input.
/// </summary>
public sealed class CombatPosturePressureComposer
{
    private readonly VitalityPostureConversionCalculator _vitalityConversion;

    public CombatPosturePressureComposer(VitalityPostureConversionCalculator? vitalityConversion = null) =>
        _vitalityConversion = vitalityConversion ?? new VitalityPostureConversionCalculator();

    public CombatPosturePressureBreakdown Compose(
        decimal effectiveDirectVitalityDamage,
        decimal targetMaximumTotalVitality,
        decimal targetMaximumPosture,
        decimal blockedPhysicalPressure)
    {
        if (blockedPhysicalPressure < 0m)
            throw new ArgumentOutOfRangeException(nameof(blockedPhysicalPressure));

        var directPressure = _vitalityConversion.Calculate(
            effectiveDirectVitalityDamage,
            targetMaximumTotalVitality,
            targetMaximumPosture);

        return new CombatPosturePressureBreakdown(directPressure, blockedPhysicalPressure);
    }
}
