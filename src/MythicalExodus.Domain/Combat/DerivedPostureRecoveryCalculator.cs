using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Adapter between the resource consumer contract and the existing temporal
/// Posture recovery rule. The contract expresses the base rate as percent per
/// second; this adapter explicitly converts it to the fraction used by the
/// temporal recovery calculator.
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
        ResourceStatisticsContract statistics,
        decimal elapsedSeconds,
        bool pressureReceivedDuringInterval)
    {
        ArgumentNullException.ThrowIfNull(currentState);
        ArgumentNullException.ThrowIfNull(statistics);

        var currentTotalVitality = currentState.Vitality.Bars.Sum(bar => bar.Current);
        var maximumTotalVitality = currentState.Vitality.Bars.Sum(bar => bar.Maximum);
        var baseRecoveryFraction = statistics.PostureRecoveryRate.Value / 100m;

        return _recoveryCalculator.Calculate(
            currentTotalVitality,
            maximumTotalVitality,
            currentState.Posture.Maximum,
            baseRecoveryFraction,
            elapsedSeconds,
            pressureReceivedDuringInterval);
    }
}
