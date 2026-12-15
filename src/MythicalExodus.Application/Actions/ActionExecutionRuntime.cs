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

/// <summary>Snapshot of the shared action clock and active executions only.</summary>
public sealed record ActionExecutionRuntimeState(
    long CurrentTick,
    long NextInstanceId,
    IReadOnlyList<ActionExecutionRuntimeEntry> ActiveExecutions);

/// <summary>Runtime view of an action owned by an actor.</summary>
public sealed record ActiveActionExecution(
    long InstanceId,
    EntityId ActorId,
    ActionExecution Execution);

/// <summary>A timeline marker emitted while advancing one concrete execution.</summary>
public sealed record ActionTimelineEventOccurrence(
    long InstanceId,
    EntityId ActorId,
    long Tick,
    ActionTimelineEvent Event);

/// <summary>
/// Shared deterministic runtime for admitted action executions. It owns the
/// logical clock and active instances only. It does not admit, queue, prioritize,
/// or decide concurrency; those rules belong to the consuming subsystem.
/// </summary>
public sealed class ActionExecutionRuntime
{
    private readonly Dictionary<EntityId, List<ActiveActionExecution>> _active = [];
    private long _currentTick;
    private long _nextInstanceId = 1;

    public ActionExecutionRuntime(long initialTick = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialTick);
        _currentTick = initialTick;
    }

    public event Action? StateChanged;
    public long CurrentTick => _currentTick;

    /// <summary>Restores the monotonic ID sequence before active executions are restored.</summary>
    public void RestoreNextInstanceId(long nextInstanceId)
    {
        if (_active.Count != 0 || nextInstanceId <= 0 ||
            _active.Values.SelectMany(items => items).Any())
            throw new InvalidOperationException("The execution sequence can only be restored into an empty runtime.");
        if (nextInstanceId < _nextInstanceId)
            throw new ArgumentOutOfRangeException(nameof(nextInstanceId), "The execution sequence cannot move backwards.");
        _nextInstanceId = nextInstanceId;
    }

    /// <summary>Reserves an execution identity for an external admission policy.</summary>
    public long ReserveInstanceId()
    {
        var id = _nextInstanceId++;
        StateChanged?.Invoke();
        return id;
    }

    public long Start(EntityId actorId, ActionTimelineDefinition definition)
    {
        var instanceId = ReserveInstanceId();
        StartWithInstanceId(actorId, instanceId, definition);
        return instanceId;
    }

    /// <summary>Starts an explicitly admitted execution with an identity reserved by this runtime.</summary>
    public void StartWithInstanceId(EntityId actorId, long instanceId, ActionTimelineDefinition definition)
    {
        ValidateActor(actorId);
        ArgumentNullException.ThrowIfNull(definition);
        if (instanceId <= 0 || instanceId >= _nextInstanceId)
            throw new ArgumentOutOfRangeException(nameof(instanceId), "The execution ID must already be reserved.");
        if (_active.Values.SelectMany(items => items).Any(item => item.InstanceId == instanceId))
            throw new InvalidOperationException("The execution ID is already active.");

        if (!_active.TryGetValue(actorId, out var executions))
        {
            executions = [];
            _active.Add(actorId, executions);
        }

        executions.Add(new ActiveActionExecution(
            instanceId, actorId, ActionExecution.Start(definition, _currentTick)));
        StateChanged?.Invoke();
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

        if (!_active.TryGetValue(actorId, out var executions))
        {
            executions = [];
            _active.Add(actorId, executions);
        }
        executions.Add(new ActiveActionExecution(instanceId, actorId, execution));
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
        if (!_active.Remove(actorId, out var executions))
            return 0;
        StateChanged?.Invoke();
        return executions.Count;
    }

    public bool TryCancel(EntityId actorId, long instanceId)
    {
        if (!_active.TryGetValue(actorId, out var executions))
            return false;
        var index = executions.FindIndex(item => item.InstanceId == instanceId);
        if (index < 0 || !executions[index].Execution.TryCancelAt(_currentTick, out _))
            return false;
        executions.RemoveAt(index);
        if (executions.Count == 0)
            _active.Remove(actorId);
        StateChanged?.Invoke();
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

        var emitted = new List<ActionTimelineEventOccurrence>();
        foreach (var pair in _active)
        {
            foreach (var active in pair.Value)
            {
                foreach (var marker in active.Execution.GetEventsCrossedByAdvance(
                    active.Execution.CurrentTick, tick))
                {
                    emitted.Add(new ActionTimelineEventOccurrence(
                        active.InstanceId,
                        active.ActorId,
                        checked(active.Execution.StartedAtTick + marker.Tick),
                        marker));
                }
            }
        }

        _currentTick = tick;
        foreach (var pair in _active.ToArray())
        {
            for (var index = 0; index < pair.Value.Count; index++)
            {
                var current = pair.Value[index];
                pair.Value[index] = current with
                {
                    Execution = current.Execution.AdvanceTo(tick)
                };
            }

            pair.Value.RemoveAll(item => item.Execution.Phase is
                ActionExecutionPhase.Completed or ActionExecutionPhase.Cancelled);
            if (pair.Value.Count == 0)
                _active.Remove(pair.Key);
        }

        StateChanged?.Invoke();
        return emitted.OrderBy(item => item.Tick).ThenBy(item => item.InstanceId).ToArray();
    }

    /// <summary>Reads markers authored exactly at the current tick, including start-of-action markers.</summary>
    public IReadOnlyList<ActionTimelineEventOccurrence> GetEventsAtCurrentTick() =>
        _active.Values.SelectMany(items => items)
            .SelectMany(active => active.Execution.GetEventsAt(_currentTick)
                .Select(marker => new ActionTimelineEventOccurrence(
                    active.InstanceId, active.ActorId, _currentTick, marker)))
            .OrderBy(item => item.InstanceId)
            .ToArray();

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
                .ToArray());

    public static ActionExecutionRuntime RestoreState(
        ActionExecutionRuntimeState state,
        Func<ActionId, ActionTimelineDefinition> resolveDefinition)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(resolveDefinition);
        if (state.CurrentTick < 0 || state.NextInstanceId <= 0 || state.ActiveExecutions is null)
            throw new InvalidDataException("The action runtime snapshot has an invalid clock, sequence or execution list.");

        var runtime = new ActionExecutionRuntime(state.CurrentTick)
        {
            _nextInstanceId = state.NextInstanceId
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

        return runtime;
    }
}