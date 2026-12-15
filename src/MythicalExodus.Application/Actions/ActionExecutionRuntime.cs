using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Actions;

/// <summary>Serializable identity and clock data for one active action execution.</summary>
public sealed record ActionExecutionRuntimeEntry(
    long InstanceId,
    Guid ActorId,
    string ActionId,
    long StartedAtTick,
    long CurrentTick);

/// <summary>Snapshot of the shared clock, active executions, pending events and external reservations.</summary>
public sealed record ActionExecutionRuntimeState(
    long CurrentTick,
    long NextInstanceId,
    IReadOnlyList<ActionExecutionRuntimeEntry> ActiveExecutions,
    IReadOnlyList<ActionTimelineEventOccurrence>? PendingEvents = null,
    long NextEventSequence = 1,
    IReadOnlyList<long>? ReservedInstanceIds = null);

/// <summary>Runtime view of an action owned by an actor.</summary>
public sealed record ActiveActionExecution(
    long InstanceId,
    EntityId ActorId,
    ActionExecution Execution);

/// <summary>A durable, sequenced timeline marker emitted by one concrete execution.</summary>
public sealed record ActionTimelineEventOccurrence(
    long Sequence,
    long InstanceId,
    Guid ActorId,
    string ActionId,
    long Tick,
    ActionTimelineEvent Event);

/// <summary>All currently pending timeline markers for one action instance.</summary>
public sealed record ActionTimelineEventBatch(
    long InstanceId,
    Guid ActorId,
    string ActionId,
    IReadOnlyList<ActionTimelineEventOccurrence> Events);

/// <summary>
/// Shared deterministic runtime for admitted action executions. It owns the
/// logical clock and active instances only. It does not admit, queue, prioritize,
/// or decide concurrency; those rules belong to the consuming subsystem.
/// </summary>
public sealed class ActionExecutionRuntime
{
    private Dictionary<EntityId, List<ActiveActionExecution>> _active = [];
    private HashSet<long> _reservedInstanceIds = [];
    private List<ActionTimelineEventOccurrence> _pendingEvents = [];
    private long _currentTick;
    private long _nextInstanceId = 1;
    private long _nextEventSequence = 1;

    public ActionExecutionRuntime(long initialTick = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialTick);
        _currentTick = initialTick;
    }

    public long CurrentTick => _currentTick;

    /// <summary>Ensures an externally persisted pending intent owns its reserved identity.</summary>
    public void EnsureReservedInstanceId(long instanceId)
    {
        if (instanceId <= 0 || instanceId >= _nextInstanceId ||
            _active.Values.SelectMany(items => items).Any(item => item.InstanceId == instanceId))
            throw new InvalidDataException("The pending action ID is invalid or already active.");
        var nextReservations = new HashSet<long>(_reservedInstanceIds) { instanceId };
        _reservedInstanceIds = nextReservations;
    }

    /// <summary>Releases an identity when its external pending intent is discarded or replaced.</summary>
    public bool ReleaseReservedInstanceId(long instanceId)
    {
        if (!_reservedInstanceIds.Contains(instanceId))
            return false;
        var nextReservations = new HashSet<long>(_reservedInstanceIds);
        nextReservations.Remove(instanceId);
        _reservedInstanceIds = nextReservations;
        return true;
    }

    /// <summary>Restores an identity retained by an external admission policy.</summary>
    public void RestoreReservedInstanceId(long instanceId)
    {
        if (instanceId <= 0 || instanceId >= _nextInstanceId ||
            _active.Values.SelectMany(items => items).Any(item => item.InstanceId == instanceId) ||
            !_reservedInstanceIds.Add(instanceId))
            throw new InvalidDataException("The restored reserved action ID is invalid, active or duplicated.");
    }

    /// <summary>Restores the monotonic ID sequence before active executions are restored.</summary>
    public void RestoreNextInstanceId(long nextInstanceId)
    {
        if (_active.Count != 0 || _reservedInstanceIds.Count != 0 || nextInstanceId <= 0)
            throw new InvalidOperationException("The execution sequence can only be restored into an empty runtime.");
        if (nextInstanceId < _nextInstanceId)
            throw new ArgumentOutOfRangeException(nameof(nextInstanceId), "The execution sequence cannot move backwards.");
        _nextInstanceId = nextInstanceId;
    }

    /// <summary>Reserves an execution identity for an external admission policy.</summary>
    public long ReserveInstanceId()
    {
        var id = _nextInstanceId;
        var next = checked(id + 1);
        var nextReservations = new HashSet<long>(_reservedInstanceIds) { id };
        _reservedInstanceIds = nextReservations;
        _nextInstanceId = next;
        return id;
    }

    /// <summary>
    /// Starts an action as one runtime mutation: identity allocation, execution
    /// creation and start-tick markers are committed together.
    /// </summary>
    public long Start(EntityId actorId, ActionTimelineDefinition definition)
    {
        ValidateActor(actorId);
        ArgumentNullException.ThrowIfNull(definition);
        var instanceId = _nextInstanceId;
        var nextInstanceId = checked(instanceId + 1);
        var execution = ActionExecution.Start(definition, _currentTick);
        var startEvents = CreateOccurrences(instanceId, actorId, execution, _currentTick, _nextEventSequence);
        var nextEventSequence = checked(_nextEventSequence + startEvents.Count);

        var nextActive = CloneActiveExecutions();
        AddActiveExecution(nextActive, new ActiveActionExecution(instanceId, actorId, execution));
        var nextPendingEvents = new List<ActionTimelineEventOccurrence>(_pendingEvents);
        nextPendingEvents.AddRange(startEvents);

        _active = nextActive;
        _pendingEvents = nextPendingEvents;
        _nextInstanceId = nextInstanceId;
        _nextEventSequence = nextEventSequence;
        return instanceId;
    }

    /// <summary>Starts an explicitly admitted execution with an identity reserved by this runtime.</summary>
    public void StartWithInstanceId(EntityId actorId, long instanceId, ActionTimelineDefinition definition)
    {
        ValidateActor(actorId);
        ArgumentNullException.ThrowIfNull(definition);
        if (instanceId <= 0 || !_reservedInstanceIds.Contains(instanceId))
            throw new ArgumentOutOfRangeException(nameof(instanceId), "The execution ID must be reserved and not yet consumed.");
        if (_active.Values.SelectMany(items => items).Any(item => item.InstanceId == instanceId))
            throw new InvalidOperationException("The execution ID is already active.");

        var execution = ActionExecution.Start(definition, _currentTick);
        var startEvents = CreateOccurrences(instanceId, actorId, execution, _currentTick, _nextEventSequence);
        var nextEventSequence = checked(_nextEventSequence + startEvents.Count);

        var nextActive = CloneActiveExecutions();
        AddActiveExecution(nextActive, new ActiveActionExecution(instanceId, actorId, execution));
        var nextReservations = new HashSet<long>(_reservedInstanceIds);
        nextReservations.Remove(instanceId);
        var nextPendingEvents = new List<ActionTimelineEventOccurrence>(_pendingEvents);
        nextPendingEvents.AddRange(startEvents);

        _active = nextActive;
        _reservedInstanceIds = nextReservations;
        _pendingEvents = nextPendingEvents;
        _nextEventSequence = nextEventSequence;
    }

    /// <summary>Restores an active execution from a domain adapter using the shared clock and identity.</summary>
    public void RestoreExecution(
        EntityId actorId,
        long instanceId,
        ActionTimelineDefinition definition,
        long startedAtTick,
        long currentTick)
    {
        ValidateActor(actorId);
        ArgumentNullException.ThrowIfNull(definition);
        if (instanceId <= 0 || startedAtTick < 0 || currentTick < startedAtTick ||
            currentTick > _currentTick || instanceId >= _nextInstanceId)
            throw new InvalidDataException("The restored action execution identity or ticks are invalid.");
        if (_active.Values.SelectMany(items => items).Any(item => item.InstanceId == instanceId))
            throw new InvalidDataException("The restored action execution ID is duplicated.");

        var execution = ActionExecution.Start(definition, startedAtTick).AdvanceTo(currentTick);
        if (execution.Phase is ActionExecutionPhase.Completed or ActionExecutionPhase.Cancelled)
            throw new InvalidDataException("A completed action cannot be restored as active.");

        AddActiveExecution(_active, new ActiveActionExecution(instanceId, actorId, execution));
    }

    private Dictionary<EntityId, List<ActiveActionExecution>> CloneActiveExecutions() =>
        _active.ToDictionary(pair => pair.Key, pair => new List<ActiveActionExecution>(pair.Value));

    private static void AddActiveExecution(
        Dictionary<EntityId, List<ActiveActionExecution>> target,
        ActiveActionExecution execution)
    {
        if (!target.TryGetValue(execution.ActorId, out var executions))
        {
            executions = [];
            target.Add(execution.ActorId, executions);
        }
        executions.Add(execution);
    }

    private static void ValidateActor(EntityId actorId)
    {
        if (actorId.Value == Guid.Empty)
            throw new ArgumentException("A valid actor identifier is required.", nameof(actorId));
    }

    public IReadOnlyList<ActiveActionExecution> GetActive(EntityId actorId) =>
        _active.TryGetValue(actorId, out var executions)
            ? executions.AsReadOnly()
            : Array.Empty<ActiveActionExecution>();

    /// <summary>Ends every active execution owned by an actor when its runtime context is removed.</summary>
    public int CancelAllForActor(EntityId actorId)
    {
        if (!_active.TryGetValue(actorId, out var executions))
            return 0;
        var nextActive = CloneActiveExecutions();
        nextActive.Remove(actorId);
        _active = nextActive;
        return executions.Count;
    }

    public bool TryCancel(EntityId actorId, long instanceId)
    {
        if (!_active.TryGetValue(actorId, out var executions))
            return false;
        var index = executions.FindIndex(item => item.InstanceId == instanceId);
        if (index < 0 || !executions[index].Execution.TryCancelAt(_currentTick, out _))
            return false;
        var nextActive = CloneActiveExecutions();
        var nextExecutions = nextActive[actorId];
        nextExecutions.RemoveAt(index);
        if (nextExecutions.Count == 0)
            nextActive.Remove(actorId);
        _active = nextActive;
        return true;
    }

    /// <summary>
    /// Advances every active execution and returns all timeline markers crossed
    /// during the interval, even when the caller advances more than one tick.
    /// Marker effects remain the responsibility of the consuming subsystem.
    /// </summary>
    public IReadOnlyList<ActionTimelineEventOccurrence> AdvanceTo(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        if (tick < _currentTick)
            throw new ArgumentOutOfRangeException(nameof(tick), "The shared action clock cannot move backwards.");
        if (tick == _currentTick)
            return Array.Empty<ActionTimelineEventOccurrence>();

        // Build the complete candidate state before mutating the live runtime.
        // A failure while calculating any action leaves every execution and the
        // shared clock untouched.
        var nextActive = new Dictionary<EntityId, List<ActiveActionExecution>>();
        var crossedEvents = new List<(long InstanceId, Guid ActorId, string ActionId, long Tick, ActionTimelineEvent Event)>();
        var nextEventSequence = _nextEventSequence;

        foreach (var pair in _active.OrderBy(item => item.Key.Value))
        {
            var nextActorExecutions = new List<ActiveActionExecution>();
            foreach (var active in pair.Value.OrderBy(item => item.InstanceId))
            {
                var crossed = active.Execution.GetEventsCrossedByAdvance(
                    active.Execution.CurrentTick, tick);
                foreach (var marker in crossed)
                {
                    crossedEvents.Add((
                        active.InstanceId,
                        active.ActorId.Value,
                        active.Execution.Definition.ActionId.Value,
                        checked(active.Execution.StartedAtTick + marker.Tick),
                        marker));
                }

                var advanced = active.Execution.AdvanceTo(tick);
                if (advanced.Phase is not (ActionExecutionPhase.Completed or ActionExecutionPhase.Cancelled))
                    nextActorExecutions.Add(active with { Execution = advanced });
            }

            if (nextActorExecutions.Count > 0)
                nextActive.Add(pair.Key, nextActorExecutions);
        }

        var emitted = crossedEvents
            .OrderBy(item => item.Tick)
            .ThenBy(item => item.ActorId)
            .ThenBy(item => item.InstanceId)
            .ThenBy(item => item.Event.Tick)
            .Select(item =>
            {
                var sequence = nextEventSequence;
                nextEventSequence = checked(nextEventSequence + 1);
                return new ActionTimelineEventOccurrence(
                    sequence, item.InstanceId, item.ActorId, item.ActionId, item.Tick, item.Event);
            })
            .ToArray();

        // Commit point: all potentially failing timeline calculations completed.
        var nextPendingEvents = new List<ActionTimelineEventOccurrence>(_pendingEvents);
        nextPendingEvents.AddRange(emitted);

        _active = nextActive;
        _currentTick = tick;
        _nextEventSequence = nextEventSequence;
        _pendingEvents = nextPendingEvents;
        return Array.AsReadOnly(emitted);
    }

    /// <summary>Returns all unacknowledged timeline events in deterministic sequence order.</summary>
    public IReadOnlyList<ActionTimelineEventOccurrence> GetPendingEvents() =>
        _pendingEvents.OrderBy(item => item.Sequence).ToArray();

    /// <summary>Groups the durable outbox by action so consumers can process each action atomically.</summary>
    public IReadOnlyList<ActionTimelineEventBatch> GetPendingEventBatches() =>
        _pendingEvents
            .GroupBy(item => item.InstanceId)
            .Select(group =>
            {
                var events = group.OrderBy(item => item.Sequence).ToArray();
                return new ActionTimelineEventBatch(
                    group.Key, events[0].ActorId, events[0].ActionId, Array.AsReadOnly(events));
            })
            .OrderBy(batch => batch.Events[0].Sequence)
            .ToArray();

    /// <summary>
    /// Acknowledges a complete consumer transaction. All sequence IDs are validated
    /// before any pending event is removed; partial acknowledgement is never allowed.
    /// </summary>
    public void AcknowledgeEvents(IReadOnlyCollection<long> sequences)
    {
        ArgumentNullException.ThrowIfNull(sequences);
        if (sequences.Count == 0)
            return;

        var requested = sequences.ToHashSet();
        if (requested.Count != sequences.Count ||
            requested.Any(sequence => sequence <= 0) ||
            requested.Count != _pendingEvents.Count(item => requested.Contains(item.Sequence)))
            throw new InvalidOperationException("The acknowledgement must contain unique IDs for pending timeline events only.");

        var acknowledgedActions = _pendingEvents
            .Where(item => requested.Contains(item.Sequence))
            .Select(item => item.InstanceId)
            .ToHashSet();
        foreach (var instanceId in acknowledgedActions)
        {
            var allPendingForAction = _pendingEvents
                .Where(item => item.InstanceId == instanceId)
                .Select(item => item.Sequence)
                .ToHashSet();
            if (!allPendingForAction.IsSubsetOf(requested))
                throw new InvalidOperationException(
                    "Timeline events for one action must be acknowledged as a complete pending group.");
        }

        var nextPendingEvents = _pendingEvents
            .Where(item => !requested.Contains(item.Sequence))
            .ToList();
        _pendingEvents = nextPendingEvents;
    }

    /// <summary>
    /// Reads unacknowledged markers authored exactly at the current tick.
    /// Acknowledged markers are not replayed by this read API.
    /// </summary>
    public IReadOnlyList<ActionTimelineEventOccurrence> GetEventsAtCurrentTick() =>
        _pendingEvents.Where(item => item.Tick == _currentTick)
            .OrderBy(item => item.Sequence)
            .ToArray();

    private List<ActionTimelineEventOccurrence> CreateOccurrences(
        long instanceId,
        EntityId actorId,
        ActionExecution execution,
        long tick,
        long firstSequence)
    {
        var markers = execution.GetEventsAt(tick);
        var occurrences = new List<ActionTimelineEventOccurrence>(markers.Count);
        var sequence = firstSequence;
        _ = checked(sequence + markers.Count);
        foreach (var marker in markers)
        {
            occurrences.Add(new ActionTimelineEventOccurrence(
                sequence, instanceId, actorId.Value, execution.Definition.ActionId.Value, tick, marker));
            sequence = checked(sequence + 1);
        }
        return occurrences;
    }

    public ActionExecutionRuntimeState CaptureState() =>
        new(
            _currentTick,
            _nextInstanceId,
            _active.Values.SelectMany(items => items)
                .OrderBy(item => item.InstanceId)
                .Select(item => new ActionExecutionRuntimeEntry(
                    item.InstanceId,
                    item.ActorId.Value,
                    item.Execution.Definition.ActionId.Value,
                    item.Execution.StartedAtTick,
                    item.Execution.CurrentTick))
                .ToArray(),
            GetPendingEvents(),
            _nextEventSequence,
            _reservedInstanceIds.Order().ToArray());

    public static ActionExecutionRuntime RestoreState(
        ActionExecutionRuntimeState state,
        Func<ActionId, ActionTimelineDefinition> resolveDefinition)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(resolveDefinition);
        if (state.CurrentTick < 0 || state.NextInstanceId <= 0 || state.ActiveExecutions is null ||
            state.NextEventSequence <= 0)
            throw new InvalidDataException("The action runtime snapshot has an invalid clock, sequence or execution list.");

        var runtime = new ActionExecutionRuntime(state.CurrentTick)
        {
            _nextInstanceId = state.NextInstanceId,
            _nextEventSequence = state.NextEventSequence
        };
        var usedIds = new HashSet<long>();
        foreach (var entry in state.ActiveExecutions.OrderBy(item => item.InstanceId))
        {
            if (entry is null || entry.InstanceId <= 0 || entry.InstanceId >= state.NextInstanceId ||
                entry.ActorId == Guid.Empty || string.IsNullOrWhiteSpace(entry.ActionId) ||
                entry.StartedAtTick < 0 || entry.CurrentTick < entry.StartedAtTick ||
                entry.CurrentTick > state.CurrentTick || !usedIds.Add(entry.InstanceId))
                throw new InvalidDataException("The action runtime snapshot contains an invalid or duplicated execution.");

            var definition = resolveDefinition(new ActionId(entry.ActionId));
            if (definition.ActionId.Value != entry.ActionId)
                throw new InvalidDataException("The resolved action definition does not match the persisted action identifier.");
            var execution = ActionExecution.Start(definition, entry.StartedAtTick)
                .AdvanceTo(entry.CurrentTick);
            if (execution.Phase is ActionExecutionPhase.Completed or ActionExecutionPhase.Cancelled)
                throw new InvalidDataException("Completed actions cannot be restored as active executions.");

            var actorId = new EntityId(entry.ActorId);
            if (!runtime._active.TryGetValue(actorId, out var actorExecutions))
            {
                actorExecutions = [];
                runtime._active.Add(actorId, actorExecutions);
            }
            actorExecutions.Add(new ActiveActionExecution(entry.InstanceId, actorId, execution));
        }

        var reservedIds = state.ReservedInstanceIds ?? Array.Empty<long>();
        foreach (var reservedId in reservedIds)
        {
            if (reservedId <= 0 || reservedId >= state.NextInstanceId ||
                usedIds.Contains(reservedId) || !runtime._reservedInstanceIds.Add(reservedId))
                throw new InvalidDataException("The action runtime snapshot contains an invalid, active or duplicated reserved identity.");
        }

        var pendingEvents = state.PendingEvents ?? Array.Empty<ActionTimelineEventOccurrence>();
        var pendingSequences = new HashSet<long>();
        var pendingActionIdentities = new Dictionary<long, (Guid ActorId, string ActionId, long StartedAtTick)>();
        var pendingDefinitions = new Dictionary<string, ActionTimelineDefinition>(StringComparer.Ordinal);
        foreach (var pending in pendingEvents.OrderBy(item => item.Sequence))
        {
            if (pending is null || pending.Sequence <= 0 || pending.Sequence >= state.NextEventSequence ||
                pending.InstanceId <= 0 || pending.InstanceId >= state.NextInstanceId ||
                pending.ActorId == Guid.Empty || string.IsNullOrWhiteSpace(pending.ActionId) || pending.Tick < 0 ||
                pending.Tick > state.CurrentTick || pending.Event is null ||
                string.IsNullOrWhiteSpace(pending.Event.EventId) || pending.Event.Tick < 0 ||
                pending.Event.Tick > pending.Tick ||
                runtime._reservedInstanceIds.Contains(pending.InstanceId) ||
                !pendingSequences.Add(pending.Sequence))
                throw new InvalidDataException("The action runtime snapshot contains an invalid or duplicated pending event.");

            if (!pendingDefinitions.TryGetValue(pending.ActionId, out var eventDefinition))
            {
                eventDefinition = resolveDefinition(new ActionId(pending.ActionId));
                if (eventDefinition is null || eventDefinition.ActionId.Value != pending.ActionId)
                    throw new InvalidDataException("A pending event references an unknown or mismatched action definition.");
                pendingDefinitions.Add(pending.ActionId, eventDefinition);
            }

            var authoredEvent = eventDefinition.Events.SingleOrDefault(item =>
                item.EventId == pending.Event.EventId && item.Tick == pending.Event.Tick);
            if (authoredEvent is null)
                throw new InvalidDataException("A pending event does not match a marker authored by its action definition.");

            var startedAtTick = pending.Tick - pending.Event.Tick;
            if (pendingActionIdentities.TryGetValue(pending.InstanceId, out var identity))
            {
                if (identity.ActorId != pending.ActorId || identity.ActionId != pending.ActionId ||
                    identity.StartedAtTick != startedAtTick)
                    throw new InvalidDataException("Pending events for one action instance must share its actor, definition and start tick.");
            }
            else
            {
                pendingActionIdentities.Add(
                    pending.InstanceId, (pending.ActorId, pending.ActionId, startedAtTick));
            }

            if (runtime._active.Values.SelectMany(items => items)
                .FirstOrDefault(item => item.InstanceId == pending.InstanceId) is { } active &&
                (active.ActorId.Value != pending.ActorId ||
                 active.Execution.Definition.ActionId.Value != pending.ActionId ||
                 active.Execution.StartedAtTick != startedAtTick))
                throw new InvalidDataException("A pending event does not belong to the matching active action execution.");

            runtime._pendingEvents.Add(pending);
        }

        return runtime;
    }
}