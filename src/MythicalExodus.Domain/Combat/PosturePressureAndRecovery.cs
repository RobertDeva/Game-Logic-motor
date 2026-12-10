using MythicalExodus.Domain.Calculations;

namespace MythicalExodus.Domain.Combat;

using MythicalExodus.Domain.Primitives;

public sealed record PosturePressureInput
{
    public PosturePressureInput(
        decimal basePressure,
        decimal scaledPressure,
        decimal attackMultiplier = 1m,
        decimal responseMultiplier = 1m,
        decimal affinityMultiplier = 1m,
        decimal postureResistance = 0m,
        decimal postureMultiplier = 1m)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(basePressure);
        ArgumentOutOfRangeException.ThrowIfNegative(scaledPressure);
        ArgumentOutOfRangeException.ThrowIfNegative(attackMultiplier);
        ArgumentOutOfRangeException.ThrowIfNegative(responseMultiplier);
        ArgumentOutOfRangeException.ThrowIfNegative(affinityMultiplier);
        if (postureResistance < 0m || postureResistance > 1m)
            throw new ArgumentOutOfRangeException(nameof(postureResistance));
        ArgumentOutOfRangeException.ThrowIfNegative(postureMultiplier);

        BasePressure = basePressure;
        ScaledPressure = scaledPressure;
        AttackMultiplier = attackMultiplier;
        ResponseMultiplier = responseMultiplier;
        AffinityMultiplier = affinityMultiplier;
        PostureResistance = postureResistance;
        PostureMultiplier = postureMultiplier;
    }

    public decimal BasePressure { get; }
    public decimal ScaledPressure { get; }
    public decimal AttackMultiplier { get; }
    public decimal ResponseMultiplier { get; }
    public decimal AffinityMultiplier { get; }
    public decimal PostureResistance { get; }
    public decimal PostureMultiplier { get; }
}

public sealed record PosturePressureCalculationResult(
    decimal BaseAndScaledPressure,
    decimal PressureBeforeResistance,
    decimal PressureAfterResistance,
    decimal FinalPressure);

/// <summary>Legacy generic pressure equation. Blocked physical impacts use ImpactResonanceCalculator.</summary>
public sealed class PosturePressureCalculator : ICalculationModule<PosturePressureInput, Result<PosturePressureCalculationResult>>
{
    public Result<PosturePressureCalculationResult> Calculate(PosturePressureInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var baseAndScaled = input.BasePressure + input.ScaledPressure;
        var pressureBeforeResistance = baseAndScaled *
                                      input.AttackMultiplier *
                                      input.ResponseMultiplier *
                                      input.AffinityMultiplier;
        var pressureAfterResistance = pressureBeforeResistance * (1m - input.PostureResistance);
        var finalPressure = pressureAfterResistance * input.PostureMultiplier;

        return Result<PosturePressureCalculationResult>.Success(new PosturePressureCalculationResult(
            baseAndScaled,
            pressureBeforeResistance,
            pressureAfterResistance,
            finalPressure));
    }
}

/// <summary>
/// The ZIP-approved vitality penalty: at or above 80% Vitality the multiplier is 1.
/// Below 80%, each 5 percentage-point decrease reduces the remaining recovery speed
/// by a further 10%, compounded continuously between those thresholds.
/// </summary>
public static class PostureRecoveryVitalityCurve
{
    public static decimal Evaluate(decimal vitalityRatio)
    {
        if (vitalityRatio < 0m || vitalityRatio > 1m)
            throw new ArgumentOutOfRangeException(nameof(vitalityRatio));

        if (vitalityRatio >= 0.80m)
            return 1m;

        var exponent = (double)((0.80m - vitalityRatio) / 0.05m);
        return (decimal)Math.Pow(0.90d, exponent);
    }
}

public sealed record PostureRecoveryCalculationInput(
    decimal CurrentTotalVitality,
    decimal MaximumTotalVitality,
    decimal MaximumPosture,
    decimal BaseRecoveryPercentPerSecond,
    decimal ElapsedSeconds,
    bool PressureReceivedDuringInterval);

public sealed record PostureRecoveryCalculationResult(
    decimal VitalityRatio,
    decimal VitalityRecoveryMultiplier,
    decimal BaseRecoveryPercentPerSecond,
    decimal EffectiveRecoveryPercentPerSecond,
    decimal ElapsedSeconds,
    bool PressureReceivedDuringInterval,
    decimal RecoveryAmount);

/// <summary>
/// Calculates continuous Posture recovery for both player and enemies.
/// The base rate is supplied after attribute derivation and must be between 5% and 8%
/// of maximum Posture per second. While under pressure, recovery runs at 10% of that
/// combatant's normal derived rate. The Vitality penalty applies to both rates.
/// </summary>
public sealed class PostureRecoveryCalculator : ICalculationModule<PostureRecoveryCalculationInput, Result<PostureRecoveryCalculationResult>>
{
    public const decimal MinimumBaseRecoveryPercentPerSecond = 0.05m;
    public const decimal MaximumBaseRecoveryPercentPerSecond = 0.08m;
    public const decimal UnderPressureRecoveryRateMultiplier = 0.10m;

    public Result<PostureRecoveryCalculationResult> Calculate(PostureRecoveryCalculationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return Calculate(
            input.CurrentTotalVitality,
            input.MaximumTotalVitality,
            input.MaximumPosture,
            input.BaseRecoveryPercentPerSecond,
            input.ElapsedSeconds,
            input.PressureReceivedDuringInterval);
    }

    public Result<PostureRecoveryCalculationResult> Calculate(
        decimal currentTotalVitality,
        decimal maximumTotalVitality,
        decimal maximumPosture,
        decimal baseRecoveryPercentPerSecond,
        decimal elapsedSeconds,
        bool pressureReceivedDuringInterval)
    {
        if (maximumTotalVitality <= 0m)
            return Failure("combat.posture_recovery.invalid_maximum_vitality", "Maximum total Vitality must be greater than zero.");
        if (currentTotalVitality < 0m || currentTotalVitality > maximumTotalVitality)
            return Failure("combat.posture_recovery.vitality_out_of_range", "Current total Vitality must be between zero and its maximum.");
        if (maximumPosture <= 0m)
            return Failure("combat.posture_recovery.invalid_maximum_posture", "Maximum Posture must be greater than zero.");
        if (baseRecoveryPercentPerSecond < MinimumBaseRecoveryPercentPerSecond ||
            baseRecoveryPercentPerSecond > MaximumBaseRecoveryPercentPerSecond)
        {
            return Failure(
                "combat.posture_recovery.base_rate_out_of_range",
                "The attribute-derived base recovery rate must be between 5% and 8% of maximum Posture per second.");
        }
        if (elapsedSeconds < 0m)
            return Failure("combat.posture_recovery.negative_elapsed_time", "Elapsed time cannot be negative.");

        var vitalityRatio = currentTotalVitality / maximumTotalVitality;
        var vitalityMultiplier = PostureRecoveryVitalityCurve.Evaluate(vitalityRatio);
        var baseRate = pressureReceivedDuringInterval
            ? baseRecoveryPercentPerSecond * UnderPressureRecoveryRateMultiplier
            : baseRecoveryPercentPerSecond;
        var effectiveRate = baseRate * vitalityMultiplier;
        var recoveryAmount = maximumPosture * effectiveRate * elapsedSeconds;

        return Result<PostureRecoveryCalculationResult>.Success(new PostureRecoveryCalculationResult(
            vitalityRatio,
            vitalityMultiplier,
            baseRecoveryPercentPerSecond,
            effectiveRate,
            elapsedSeconds,
            pressureReceivedDuringInterval,
            recoveryAmount));
    }

    private static Result<PostureRecoveryCalculationResult> Failure(string code, string message) =>
        Result<PostureRecoveryCalculationResult>.Failure(new GameError(code, message));
}

public sealed record PostureRecoveryApplicationResult(
    CombatantResourceState State,
    decimal RecoveryRequested,
    decimal RecoveryApplied);

public sealed class PostureRecoveryApplier
{
    public Result<PostureRecoveryApplicationResult> Apply(
        CombatantResourceState currentState,
        decimal recoveryAmount)
    {
        ArgumentNullException.ThrowIfNull(currentState);
        if (recoveryAmount < 0m)
        {
            return Result<PostureRecoveryApplicationResult>.Failure(new GameError(
                "combat.posture_recovery.negative_amount",
                "Posture recovery amount cannot be negative."));
        }

        var applied = Math.Min(currentState.Posture.Current, recoveryAmount);
        var updated = currentState.TrySetPostureValue(currentState.Posture.Current - applied);
        if (updated.IsFailure)
            return Result<PostureRecoveryApplicationResult>.Failure(updated.Error!);

        return Result<PostureRecoveryApplicationResult>.Success(new PostureRecoveryApplicationResult(
            updated.Value,
            recoveryAmount,
            applied));
    }
}
