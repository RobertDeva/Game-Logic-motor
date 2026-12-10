using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Result of one combat simulation step: the completed impact batch and the
/// temporal processing performed after that batch at the same logical instant.
/// </summary>
public sealed record CombatSimulationStepResult<TImpactBatch>(
    TImpactBatch ImpactBatch,
    CombatTemporalProcessingSummary TemporalProcessing);

/// <summary>
/// Enforces the combat-step ordering contract for Mythical Exodus.
/// The host advances its logical clock before calling this coordinator.
/// The supplied callback must resolve every impact belonging to that instant
/// synchronously, in deterministic order, and publish the resulting state
/// contracts through the authoritative temporal state store.
/// Only after the impact batch succeeds is temporal recovery/debt decay run.
/// </summary>
public sealed class CombatSimulationStepCoordinator
{
    private readonly CombatTemporalCoordinator _temporalCoordinator;

    public CombatSimulationStepCoordinator(CombatTemporalCoordinator temporalCoordinator)
    {
        _temporalCoordinator = temporalCoordinator
            ?? throw new ArgumentNullException(nameof(temporalCoordinator));
    }

    /// <summary>
    /// Resolves the complete impact phase for the clock's current instant, then
    /// processes Posture recovery and Impact Debt decay exactly once for the
    /// elapsed interval. A failed impact batch prevents temporal processing.
    ///
    /// This method does not advance the clock and does not provide a transaction
    /// across multiple combatants. The host owns clock advancement and batch
    /// construction; the temporal store provides per-combatant revision checks.
    /// </summary>
    public Result<CombatSimulationStepResult<TImpactBatch>> ProcessCurrentInstant<TImpactBatch>(
        Func<Result<TImpactBatch>> resolveCompleteImpactBatch)
    {
        ArgumentNullException.ThrowIfNull(resolveCompleteImpactBatch);

        var impactBatch = resolveCompleteImpactBatch();
        if (impactBatch.IsFailure)
            return Result<CombatSimulationStepResult<TImpactBatch>>.Failure(impactBatch.Error!);

        var temporal = _temporalCoordinator.ProcessElapsedTime();
        if (temporal.IsFailure)
            return Result<CombatSimulationStepResult<TImpactBatch>>.Failure(temporal.Error!);

        return Result<CombatSimulationStepResult<TImpactBatch>>.Success(
            new CombatSimulationStepResult<TImpactBatch>(impactBatch.Value, temporal.Value));
    }

    /// <summary>
    /// Retries only the temporal phase after a successful impact batch reported
    /// revision conflicts. This method never replays or republishes impacts.
    /// </summary>
    public Result<CombatTemporalProcessingSummary> RetryTemporalPhase() =>
        _temporalCoordinator.ProcessElapsedTime();
}
