using MythicalExodus.Application.Time;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>Simulation tick scale supplied by the host; no wall-clock time is used.</summary>
public sealed record CombatTemporalSettings
{
    public CombatTemporalSettings(decimal ticksPerSecond)
    {
        if (ticksPerSecond <= 0m)
            throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
        TicksPerSecond = ticksPerSecond;
    }

    public decimal TicksPerSecond { get; }
}

/// <summary>Summary of one deterministic temporal pass across active combatants.</summary>
public sealed record CombatTemporalProcessingSummary(
    int ProcessedCombatants,
    IReadOnlyList<EntityId> UnchangedCombatants,
    IReadOnlyList<EntityId> RevisionConflicts);

/// <summary>
/// Advances Posture recovery and Impact Debt decay from the logical simulation clock.
/// The store commit updates resources, debt, timestamp and the pressure flag together.
/// </summary>
public sealed class CombatTemporalCoordinator
{
    private readonly IGameClock _clock;
    private readonly ICombatTemporalStateStore _stateStore;
    private readonly CombatTemporalSettings _settings;
    private readonly DerivedPostureRecoveryCalculator _recoveryCalculator;
    private readonly PostureRecoveryApplier _recoveryApplier;

    public CombatTemporalCoordinator(
        IGameClock clock,
        ICombatTemporalStateStore stateStore,
        CombatTemporalSettings settings,
        DerivedPostureRecoveryCalculator? recoveryCalculator = null,
        PostureRecoveryApplier? recoveryApplier = null)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _recoveryCalculator = recoveryCalculator ?? new DerivedPostureRecoveryCalculator();
        _recoveryApplier = recoveryApplier ?? new PostureRecoveryApplier();
    }

    /// <summary>
    /// Processes the elapsed interval for every active combatant. Impacts already
    /// committed at the current logical instant are included before this pass.
    /// A revision conflict is reported per entity and can be retried without losing
    /// its elapsed interval or pending pressure flag.
    /// </summary>
    /// <summary>The authoritative logical instant currently owned by the host clock.</summary>
    public SimulationInstant CurrentInstant => _clock.Now;

    public Result<CombatTemporalProcessingSummary> ProcessElapsedTime()
    {
        var now = _clock.Now;
        var candidates = new List<(CombatTemporalState Previous, CombatTemporalState Updated)>();
        var unchanged = new List<EntityId>();

        foreach (var state in _stateStore.GetActiveCombatants())
        {
            if (now.Tick < state.LastProcessedAt.Tick)
            {
                return Failure(
                    "combat.temporal.clock_moved_backwards",
                    $"Logical time for combatant '{state.EntityId}' is earlier than its last processed instant.");
            }

            var elapsed = now.ElapsedSince(state.LastProcessedAt);
            if (elapsed.Ticks == 0)
            {
                unchanged.Add(state.EntityId);
                continue;
            }

            var elapsedSeconds = elapsed.Ticks / _settings.TicksPerSecond;
            var recovery = _recoveryCalculator.Calculate(
                state.Resources,
                state.ResourceStatistics,
                elapsedSeconds,
                state.PressureReceivedSinceLastUpdate);

            if (recovery.IsFailure)
                return Result<CombatTemporalProcessingSummary>.Failure(recovery.Error!);

            var recovered = _recoveryApplier.Apply(state.Resources, recovery.Value.RecoveryAmount);
            if (recovered.IsFailure)
                return Result<CombatTemporalProcessingSummary>.Failure(recovered.Error!);

            var decayedDebt = ImpactResonanceCalculator.DecayDebt(
                state.ImpactDebt,
                elapsedSeconds,
                state.DebtDecayTimeSeconds);

            var updated = state.WithTemporalUpdate(recovered.Value.State, decayedDebt, now);
            candidates.Add((state, updated));
        }

        var conflicts = new List<EntityId>();
        var processed = 0;
        foreach (var candidate in candidates)
        {
            if (!_stateStore.TryCommit(candidate.Previous, candidate.Updated))
            {
                conflicts.Add(candidate.Previous.EntityId);
                continue;
            }

            processed++;
        }

        return Result<CombatTemporalProcessingSummary>.Success(
            new CombatTemporalProcessingSummary(processed, unchanged, conflicts));
    }

    private static Result<CombatTemporalProcessingSummary> Failure(string code, string message) =>
        Result<CombatTemporalProcessingSummary>.Failure(new GameError(code, message));
}
