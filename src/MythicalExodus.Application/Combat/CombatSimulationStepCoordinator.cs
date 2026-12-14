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
    private SimulationInstant? _pendingTemporalInstant;
    private object? _pendingImpactBatch;
    private Type? _pendingImpactBatchType;

    /// <summary>True while this process still owes temporal work for a committed impact phase.</summary>
    public bool HasPendingTemporalPhase => _pendingTemporalInstant.HasValue;

    /// <summary>Restores an unfinished temporal phase detected from durable combatant timestamps.</summary>
    public void RestorePendingTemporalPhase(SimulationInstant instant)
    {
        if (_pendingTemporalInstant.HasValue)
            throw new InvalidOperationException("A temporal phase is already pending.");
        _pendingTemporalInstant = instant;
        _pendingImpactBatch = null;
        _pendingImpactBatchType = null;
    }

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
        Func<Result<TImpactBatch>> resolveCompleteImpactBatch,
        Action<TImpactBatch>? afterImpactBatchCommitted = null)
    {
        ArgumentNullException.ThrowIfNull(resolveCompleteImpactBatch);

        var now = _temporalCoordinator.CurrentInstant;
        if (_pendingTemporalInstant is { } pendingInstant)
        {
            if (pendingInstant != now)
            {
                return Result<CombatSimulationStepResult<TImpactBatch>>.Failure(
                    new GameError(
                        "combat.step.pending_temporal_phase",
                        "The previous logical instant still has uncommitted temporal work; retry that phase before processing another instant."));
            }

            if (_pendingImpactBatchType is null)
            {
                return Result<CombatSimulationStepResult<TImpactBatch>>.Failure(
                    new GameError("combat.step.restored_temporal_phase", "A recovered temporal phase must be retried before another impact batch is submitted."));
            }

            if (_pendingImpactBatchType != typeof(TImpactBatch))
            {
                return Result<CombatSimulationStepResult<TImpactBatch>>.Failure(
                    new GameError(
                        "combat.step.pending_batch_type_mismatch",
                        "A pending logical instant must be resumed using the same impact batch result type."));
            }

            var completedImpactBatch = (TImpactBatch)_pendingImpactBatch!;
            var retry = ProcessTemporalPhaseAndUpdatePendingState();
            if (retry.IsFailure)
                return Result<CombatSimulationStepResult<TImpactBatch>>.Failure(retry.Error!);

            return Result<CombatSimulationStepResult<TImpactBatch>>.Success(
                new CombatSimulationStepResult<TImpactBatch>(
                    completedImpactBatch,
                    retry.Value));
        }

        var impactBatch = resolveCompleteImpactBatch();
        if (impactBatch.IsFailure)
            return Result<CombatSimulationStepResult<TImpactBatch>>.Failure(impactBatch.Error!);

        _pendingTemporalInstant = now;
        _pendingImpactBatch = impactBatch.Value;
        _pendingImpactBatchType = typeof(TImpactBatch);
        afterImpactBatchCommitted?.Invoke(impactBatch.Value);

        var temporal = ProcessTemporalPhaseAndUpdatePendingState();
        if (temporal.IsFailure)
            return Result<CombatSimulationStepResult<TImpactBatch>>.Failure(temporal.Error!);

        return Result<CombatSimulationStepResult<TImpactBatch>>.Success(
            new CombatSimulationStepResult<TImpactBatch>(impactBatch.Value, temporal.Value));
    }

    /// <summary>
    /// Retries only the temporal phase after the impact batch has succeeded.
    /// The coordinator retains the completed batch identity and never invokes
    /// the impact callback again for the same logical instant.
    /// </summary>
    public Result<CombatTemporalProcessingSummary> RetryTemporalPhase() =>
        ProcessTemporalPhaseAndUpdatePendingState();

    private Result<CombatTemporalProcessingSummary> ProcessTemporalPhaseAndUpdatePendingState()
    {
        var temporal = _temporalCoordinator.ProcessElapsedTime();
        if (temporal.IsFailure)
            return temporal;

        if (temporal.Value.RevisionConflicts.Count == 0)
            ClearPendingTemporalPhase();

        return temporal;
    }

    private void ClearPendingTemporalPhase()
    {
        _pendingTemporalInstant = null;
        _pendingImpactBatch = null;
        _pendingImpactBatchType = null;
    }
}
