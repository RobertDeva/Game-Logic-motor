namespace MythicalExodus.Domain.Actions;

/// <summary>A deterministic inclusive tick interval used by a generic action timeline.</summary>
public sealed record ActionTickWindow
{
    public ActionTickWindow(int opensAtTick, int closesAtTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(opensAtTick);
        if (closesAtTick < opensAtTick)
            throw new ArgumentOutOfRangeException(nameof(closesAtTick));
        OpensAtTick = opensAtTick;
        ClosesAtTick = closesAtTick;
    }

    public int OpensAtTick { get; }
    public int ClosesAtTick { get; }
    public bool Contains(int elapsedTicks) => elapsedTicks >= OpensAtTick && elapsedTicks <= ClosesAtTick;
}

/// <summary>A logical event attached to an action timeline; consumers decide its effect.</summary>
public sealed record ActionTimelineEvent
{
    public ActionTimelineEvent(string eventId, int tick)
    {
        if (string.IsNullOrWhiteSpace(eventId))
            throw new ArgumentException("An event identifier is required.", nameof(eventId));
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        EventId = eventId;
        Tick = tick;
    }

    public string EventId { get; }
    public int Tick { get; }
}

/// <summary>
/// Engine-independent timing contract for an action. It describes logical phases
/// and synchronization points, but does not require animation, hitboxes or movement.
/// </summary>
public sealed class ActionTimelineDefinition
{
    private readonly ActionTickWindow[] _cancellationWindows;
    private readonly ActionTimelineEvent[] _events;

    public ActionTimelineDefinition(
        ActionId actionId,
        int durationTicks,
        int recoveryTicks,
        int activePhaseStartsAtTick,
        IEnumerable<ActionTimelineEvent>? events = null,
        IEnumerable<ActionTickWindow>? cancellationWindows = null)
    {
        if (!actionId.IsValid)
            throw new ArgumentException("A valid action identifier is required.", nameof(actionId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationTicks);
        ArgumentOutOfRangeException.ThrowIfNegative(recoveryTicks);
        if (activePhaseStartsAtTick < 0 || activePhaseStartsAtTick >= durationTicks)
            throw new ArgumentOutOfRangeException(nameof(activePhaseStartsAtTick));

        var suppliedEvents = (events ?? []).ToArray();
        if (suppliedEvents.Any(item => item is null))
            throw new ArgumentException("Timeline events cannot contain null entries.", nameof(events));
        _events = suppliedEvents.OrderBy(item => item.Tick).ToArray();
        if (_events.Any(item => item.Tick >= checked(durationTicks + recoveryTicks)))
            throw new ArgumentException("Timeline events must be non-null and inside the complete action duration.", nameof(events));
        if (_events.GroupBy(item => item.EventId, StringComparer.Ordinal).Any(group => group.Count() > 1))
            throw new ArgumentException("Timeline event identifiers must be unique.", nameof(events));

        var suppliedCancellationWindows = (cancellationWindows ?? []).ToArray();
        if (suppliedCancellationWindows.Any(item => item is null))
            throw new ArgumentException("Cancellation windows cannot contain null entries.", nameof(cancellationWindows));
        _cancellationWindows = suppliedCancellationWindows.OrderBy(item => item.OpensAtTick).ToArray();
        if (_cancellationWindows.Any(item =>
            item.OpensAtTick >= durationTicks || item.ClosesAtTick >= durationTicks))
            throw new ArgumentException("Cancellation windows must be inside the action movement duration.", nameof(cancellationWindows));
        for (var i = 1; i < _cancellationWindows.Length; i++)
            if (_cancellationWindows[i - 1].ClosesAtTick >= _cancellationWindows[i].OpensAtTick)
                throw new ArgumentException("Cancellation windows must not overlap.", nameof(cancellationWindows));

        ActionId = actionId;
        DurationTicks = durationTicks;
        RecoveryTicks = recoveryTicks;
        ActivePhaseStartsAtTick = activePhaseStartsAtTick;
        Events = Array.AsReadOnly(_events);
        CancellationWindows = Array.AsReadOnly(_cancellationWindows);
    }

    public ActionId ActionId { get; }
    public int DurationTicks { get; }
    public int RecoveryTicks { get; }
    public int ActivePhaseStartsAtTick { get; }
    public int TotalTicks => checked(DurationTicks + RecoveryTicks);
    public IReadOnlyList<ActionTimelineEvent> Events { get; }
    public IReadOnlyList<ActionTickWindow> CancellationWindows { get; }
}