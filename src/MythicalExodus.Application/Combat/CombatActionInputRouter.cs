using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Result of interpreting one Block input frame. A null receipt means the
/// existing Block action already covers the request, or no start was requested.
/// The intent is still returned for impact-time response resolution.
/// </summary>
public sealed record CombatBlockInputSubmission(
    CombatBlockInputIntent Intent,
    CombatActionScheduleReceipt? ScheduleReceipt);

/// <summary>
/// Bridges normalized player combat commands to immediate action admission.
/// It does not retain deferred commands: the caller's player-input policy owns
/// pending/replacement decisions. The shared scheduler owns active executions only.
/// Adapters supply approved timelines and compatibility data.
/// </summary>
public sealed class CombatActionInputRouter
{
    private readonly CombatEncounterActionScheduler _scheduler;
    private readonly CombatBlockInputInterpreter _blockInterpreter = new();

    public CombatActionInputRouter(CombatEncounterActionScheduler scheduler)
    {
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
    }

    /// <summary>Submits an already validated command using its matching action timeline.</summary>
    public CombatActionScheduleReceipt Submit(
        CombatActionRequest request,
        CombatScheduledActionKind kind,
        CombatActionTimelineDefinition timeline,
        CombatActionConcurrencyProfile? concurrency = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(timeline);

        if (request.ActionId != timeline.ActionId)
            throw new ArgumentException(
                "The command action identifier must match its authored timeline.",
                nameof(timeline));

        return _scheduler.TryScheduleImmediately(request.ActorId, kind, timeline, concurrency);
    }

    /// <summary>
    /// Attempts immediate admission without using the scheduler FIFO. Deferred
    /// commands remain the responsibility of the caller's input policy.
    /// </summary>
    public CombatActionScheduleReceipt SubmitImmediately(
        CombatActionRequest request,
        CombatScheduledActionKind kind,
        CombatActionTimelineDefinition timeline,
        CombatActionConcurrencyProfile? concurrency = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(timeline);

        if (request.ActionId != timeline.ActionId)
            throw new ArgumentException(
                "The command action identifier must match its authored timeline.",
                nameof(timeline));

        return _scheduler.TryScheduleImmediately(request.ActorId, kind, timeline, concurrency);
    }

    /// <summary>
    /// Interprets the single Block input and schedules at most one active or
    /// pending Block action per combatant. The returned intent is per-frame and
    /// must be retained by the impact caller for the corresponding tick.
    /// </summary>
    public CombatBlockInputSubmission SubmitBlockInput(
        EntityId combatantId,
        CombatBlockInputFrame input,
        CombatPerfectBlockWindow? perfectWindow,
        CombatActionTimelineDefinition blockTimeline,
        CombatActionConcurrencyProfile? concurrency = null)
    {
        if (combatantId.IsEmpty)
            throw new ArgumentException("A valid combatant identifier is required.", nameof(combatantId));
        ArgumentNullException.ThrowIfNull(blockTimeline);

        var intent = _blockInterpreter.Interpret(input, _scheduler.CurrentTick, perfectWindow);
        if (!intent.StartActionRequested ||
            _scheduler.HasActiveOrPendingAction(combatantId, CombatScheduledActionKind.Block))
        {
            return new CombatBlockInputSubmission(intent, null);
        }

        var request = new CombatActionRequest(blockTimeline.ActionId, combatantId);
        var receipt = Submit(
            request,
            CombatScheduledActionKind.Block,
            blockTimeline,
            concurrency);

        return new CombatBlockInputSubmission(intent, receipt);
    }
}
