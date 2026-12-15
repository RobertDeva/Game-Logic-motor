namespace MythicalExodus.Domain.Actions;

/// <summary>Generic lifecycle phase for a deterministic action execution.</summary>
public enum ActionExecutionPhase
{
    Startup = 0,
    Active = 1,
    Recovery = 2,
    Completed = 3,
    Cancelled = 4
}

/// <summary>
/// Immutable execution state for a generic action timeline. It advances logical
/// time only; consumers apply gameplay effects and presentation separately.
/// </summary>
public sealed record ActionExecution
{
    private ActionExecution(ActionTimelineDefinition definition, long startedAtTick, long currentTick, bool isCancelled)
    {
        Definition = definition;
        StartedAtTick = startedAtTick;
        CurrentTick = currentTick;
        IsCancelled = isCancelled;
    }

    public ActionTimelineDefinition Definition { get; }
    public long StartedAtTick { get; }
    public long CurrentTick { get; }
    public bool IsCancelled { get; }
    public int ElapsedTicks => checked((int)(CurrentTick - StartedAtTick));
    public ActionExecutionPhase Phase => GetPhase(CurrentTick);

    public static ActionExecution Start(ActionTimelineDefinition definition, long tick)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        return new ActionExecution(definition, tick, tick, false);
    }

    public ActionExecution AdvanceTo(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        if (IsCancelled)
            throw new InvalidOperationException("A cancelled action cannot be advanced.");
        if (tick < CurrentTick)
            throw new ArgumentOutOfRangeException(nameof(tick), "Action time cannot move backwards.");
        return new ActionExecution(Definition, StartedAtTick, tick, false);
    }

    public bool IsCancellableAt(long tick)
    {
        if (IsCancelled || tick < CurrentTick)
            return false;
        var elapsed = checked((int)(tick - StartedAtTick));
        var phase = GetPhase(tick);
        return (phase is ActionExecutionPhase.Startup or ActionExecutionPhase.Active) &&
               Definition.CancellationWindows.Any(window => window.Contains(elapsed));
    }

    public bool TryCancelAt(long tick, out ActionExecution? cancelled)
    {
        if (!IsCancellableAt(tick))
        {
            cancelled = null;
            return false;
        }
        cancelled = new ActionExecution(Definition, StartedAtTick, tick, true);
        return true;
    }

    public IReadOnlyList<ActionTimelineEvent> GetEventsAt(long tick)
    {
        if (tick < StartedAtTick || tick > CurrentTick)
            throw new ArgumentOutOfRangeException(nameof(tick));
        var elapsed = checked((int)(tick - StartedAtTick));
        return Definition.Events.Where(item => item.Tick == elapsed).ToArray();
    }

    /// <summary>Returns timeline markers after the first tick and through the target tick, inclusive.</summary>
    public IReadOnlyList<ActionTimelineEvent> GetEventsCrossedByAdvance(long fromTickExclusive, long toTickInclusive)
    {
        if (fromTickExclusive < StartedAtTick || toTickInclusive < fromTickExclusive)
            throw new ArgumentOutOfRangeException(nameof(fromTickExclusive));
        var fromElapsed = checked((int)(fromTickExclusive - StartedAtTick));
        var toElapsed = checked((int)(toTickInclusive - StartedAtTick));
        return Definition.Events
            .Where(item => item.Tick > fromElapsed && item.Tick <= toElapsed)
            .ToArray();
    }

    private ActionExecutionPhase GetPhase(long tick)
    {
        if (IsCancelled)
            return ActionExecutionPhase.Cancelled;
        var elapsed = tick - StartedAtTick;
        if (elapsed >= Definition.TotalTicks)
            return ActionExecutionPhase.Completed;
        if (elapsed >= Definition.DurationTicks)
            return ActionExecutionPhase.Recovery;
        return elapsed < Definition.ActivePhaseStartsAtTick
            ? ActionExecutionPhase.Startup
            : ActionExecutionPhase.Active;
    }
}