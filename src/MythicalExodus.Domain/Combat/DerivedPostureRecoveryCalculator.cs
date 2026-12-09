using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Adapter between the derived-statistics policy and the existing temporal
/// Posture recovery rule. Derived values are expressed as 5..8 percent per
/// second; the recovery calculator consumes the equivalent 0.05..0.08 fraction.
/// </summary>
public sealed class DerivedPostureRecoveryCalculator
{
    private readonly PostureRecoveryCalculator _recoveryCalculator;

    public DerivedPostureRecoveryCalculator(PostureRecoveryCalculator? recoveryCalculator = null)
    {
        _recoveryCalculator = recoveryCalculator ?? new PostureRecoveryCalculator();
    }

    public MythicalExodus.Domain.Primitives.Result<PostureRecoveryCalculationResult> Calculate(
        CombatantResourceState currentState,
        DerivedStatisticsSnapshot statistics,
        decimal elapsedSeconds,
        bool pressureReceivedDuringInterval)
    {
        ArgumentNullException.ThrowIfNull(currentState);
        ArgumentNullException.ThrowIfNull(statistics);

        var recoveryStatistic = statistics[DerivedStatisticId.PostureRecoveryRate];
        if (recoveryStatistic.Unit != DerivedStatisticUnit.PercentPerSecond)
        {
            return MythicalExodus.Domain.Primitives.Result<PostureRecoveryCalculationResult>.Failure(
                new MythicalExodus.Domain.Primitives.GameError(
                    "combat.posture_recovery.invalid_statistic_unit",
                    "Derived Posture recovery must be expressed in percent per second."));
        }

        var currentTotalVitality = currentState.Vitality.Bars.Sum(bar => bar.Current);
        var maximumTotalVitality = currentState.Vitality.Bars.Sum(bar => bar.Maximum);
        var baseRecoveryFraction = recoveryStatistic.Value / 100m;

        return _recoveryCalculator.Calculate(
            currentTotalVitality,
            maximumTotalVitality,
            currentState.Posture.Maximum,
            baseRecoveryFraction,
            elapsedSeconds,
            pressureReceivedDuringInterval);
    }
}
