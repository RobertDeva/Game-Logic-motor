using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>Functional role of an action in the shared combat action scheduler.</summary>
public enum CombatScheduledActionKind
{
    Offensive = 0,
    Block = 1,
    Dodge = 2,
    Jump = 3,
    Ability = 4,
    CombatArt = 5,
    Consumable = 6,
    Run = 7
}

/// <summary>
/// Content compatibility declarations for combinations that are explicitly
/// allowed by COMBAT-003/005. Unspecified combinations are not concurrent.
/// </summary>
public sealed record CombatActionConcurrencyProfile(
    bool IsAirCompatible = false,
    bool IsDodgeCompatible = false,
    bool IsRunCompatible = false);

public enum CombatActionScheduleStatus
{
    Started = 0,
    StartedConcurrently = 1,
    Replaced = 2,
    Queued = 3,
    Rejected = 4
}

/// <summary>Receipt for one submitted action, including deferred starts.</summary>
public sealed record CombatActionScheduleReceipt(
    long ActionInstanceId,
    CombatActionScheduleStatus Status,
    long? StartedAtTick,
    string? Reason = null);

/// <summary>Read-only view of one action currently executing for a combatant.</summary>
public sealed record CombatScheduledActionSnapshot(
    long ActionInstanceId,
    EntityId CombatantId,
    CombatScheduledActionKind Kind,
    CombatActionExecution Execution,
    CombatActionConcurrencyProfile Concurrency);

/// <summary>
/// Deterministic encounter-level scheduler for concurrent action timelines.
/// It owns action execution and ordering, not movement, geometry, animation or
/// impact resolution. All times are integer simulation ticks.
/// </summary>
public sealed class CombatEncounterActionScheduler
{
    private readonly Dictionary<EntityId, CombatantRole> _combatants = [];
    private readonly Dictionary<EntityId, List<ScheduledAction>> _activeActions = [];
    private readonly Dictionary<EntityId, Queue<PendingAction>> _pendingActions = [];
    private readonly HashSet<EntityId> _inactiveCombatants = [];
    private long _currentTick;
    private long _nextActionInstanceId = 1;

    public CombatEncounterActionScheduler(long initialTick = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialTick);
        _currentTick = initialTick;
    }

    public long CurrentTick => _currentTick;

    public bool IsRegistered(EntityId combatantId) =>
        _combatants.ContainsKey(combatantId);

    public CombatantRole GetCombatantRole(EntityId combatantId)
    {
        if (!_combatants.TryGetValue(combatantId, out var role))
            throw new KeyNotFoundException($"Combatant '{combatantId}' is not registered in this encounter.");
        return role;
    }

    public void RegisterCombatant(EntityId combatantId, CombatantRole role)
    {
        if (combatantId.IsEmpty)
            throw new ArgumentException("A combatant requires a valid entity identifier.", nameof(combatantId));
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role));
        if (!_combatants.TryAdd(combatantId, role))
            throw new InvalidOperationException($"Combatant '{combatantId}' is already registered.");

        _activeActions.Add(combatantId, []);
        _pendingActions.Add(combatantId, new Queue<PendingAction>());
    }

    /// <summary>
    /// Removes a combatant's actions and pending requests when it leaves the
    /// active encounter. Re-activation starts with no inherited actions.
    /// </summary>
    public void SetCombatantActive(EntityId combatantId, bool isActive)
    {
        EnsureRegistered(combatantId);
        if (isActive)
        {
            _inactiveCombatants.Remove(combatantId);
            return;
        }

        _inactiveCombatants.Add(combatantId);
        _activeActions[combatantId].Clear();
        _pendingActions[combatantId].Clear();
    }

    /// <summary>
    /// Submits an action at the scheduler's current tick. Compatible actions may
    /// coexist with Dodge, Jump or Run; other conflicts are replaced only when
    /// every conflicting player action is inside an authored cancellation window.
    /// Otherwise the request waits in FIFO order.
    /// </summary>
    public CombatActionScheduleReceipt Schedule(
        EntityId combatantId,
        CombatScheduledActionKind kind,
        CombatActionTimelineDefinition definition,
        CombatActionConcurrencyProfile? concurrency = null)
    {
        if (!_combatants.TryGetValue(combatantId, out var role))
            throw new KeyNotFoundException($"Combatant '{combatantId}' is not registered in this encounter.");
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        ArgumentNullException.ThrowIfNull(definition);

        var profile = concurrency ?? new CombatActionConcurrencyProfile();
        var pending = new PendingAction(
            _nextActionInstanceId++,
            kind,
            definition,
            profile);

        if (_inactiveCombatants.Contains(combatantId))
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Rejected,
                null,
                "The combatant is not active in this encounter.");

        var prohibitedReason = GetProhibitedCombinationReason(
            _activeActions[combatantId],
            pending);
        if (prohibitedReason is not null)
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Rejected,
                null,
                prohibitedReason);

        var queue = _pendingActions[combatantId];
        if (queue.Count > 0)
        {
            queue.Enqueue(pending);
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Queued,
                null,
                "An earlier action request is still waiting.");
        }

        var receipt = TryStart(combatantId, role, pending);
        if (receipt.Status == CombatActionScheduleStatus.Queued)
            queue.Enqueue(pending);
        return receipt;
    }

    /// <summary>
    /// Advances every active action to the same logical instant, removes completed
    /// actions, then starts eligible queued requests in deterministic FIFO order.
    /// </summary>
    public IReadOnlyList<CombatScheduledActionSnapshot> AdvanceTo(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        if (tick < _currentTick)
            throw new ArgumentOutOfRangeException(nameof(tick), "An encounter action scheduler cannot move backwards.");

        while (true)
        {
            var nextCompletionTick = _activeActions.Values
                .SelectMany(actions => actions)
                .Select(action => checked(action.Execution.StartedAtTick + action.Execution.Definition.TotalTicks))
                .Where(completionTick => completionTick > _currentTick)
                .DefaultIfEmpty(long.MaxValue)
                .Min();

            if (nextCompletionTick > tick)
                break;

            _currentTick = nextCompletionTick;
            AdvanceActiveActionsToCurrentTick();
            ProcessAllPending();
        }

        _currentTick = tick;
        AdvanceActiveActionsToCurrentTick();
        ProcessAllPending();

        return _combatants.Keys
            .OrderBy(id => id.Value)
            .SelectMany(GetActiveActions)
            .ToArray();
    }

    public IReadOnlyList<CombatScheduledActionSnapshot> GetAllActiveActions() =>
        _combatants.Keys
            .OrderBy(id => id.ToString(), StringComparer.Ordinal)
            .SelectMany(GetActiveActions)
            .ToArray();

    public IReadOnlyList<CombatScheduledActionSnapshot> GetActiveActions(EntityId combatantId)
    {
        EnsureRegistered(combatantId);
        return _activeActions[combatantId]
            .OrderBy(action => action.ActionInstanceId)
            .Select(ToSnapshot)
            .ToArray();
    }

    public int GetPendingActionCount(EntityId combatantId)
    {
        EnsureRegistered(combatantId);
        return _pendingActions[combatantId].Count;
    }

    /// <summary>Returns whether an action of the requested kind is active or waiting in this combatant's FIFO queue.</summary>
    public bool HasActiveOrPendingAction(EntityId combatantId, CombatScheduledActionKind kind)
    {
        EnsureRegistered(combatantId);
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));

        return _activeActions[combatantId].Any(action => action.Kind == kind) ||
               _pendingActions[combatantId].Any(action => action.Kind == kind);
    }

    private CombatActionScheduleReceipt TryStart(
        EntityId combatantId,
        CombatantRole role,
        PendingAction pending)
    {
        var active = _activeActions[combatantId];
        var prohibitedReason = GetProhibitedCombinationReason(active, pending);
        if (prohibitedReason is not null)
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Rejected,
                null,
                prohibitedReason);

        var conflicts = active
            .Where(existing => !CanCoexist(existing, pending))
            .ToArray();

        var survivingRootMotion = active.Any(existing =>
            existing.Execution.Definition.RootMotion is not null &&
            conflicts.All(conflict => conflict.ActionInstanceId != existing.ActionInstanceId));
        if (pending.Definition.RootMotion is not null && survivingRootMotion)
        {
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Queued,
                null,
                "A combatant cannot execute multiple root-motion profiles simultaneously without an authored blending policy.");
        }

        if (conflicts.Length == 0)
        {
            var status = active.Count == 0
                ? CombatActionScheduleStatus.Started
                : CombatActionScheduleStatus.StartedConcurrently;
            StartAction(combatantId, active, pending);
            return new CombatActionScheduleReceipt(pending.ActionInstanceId, status, _currentTick);
        }

        if (role == CombatantRole.Player &&
            conflicts.All(existing => IsPlayerCancellationAllowed(existing)))
        {
            foreach (var conflict in conflicts)
            {
                if (!conflict.Execution.TryCancelAt(_currentTick, out _))
                    throw new InvalidOperationException("A previously validated cancellation window became unavailable.");

                active.Remove(conflict);
            }

            StartAction(combatantId, active, pending);
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Replaced,
                _currentTick);
        }

        return new CombatActionScheduleReceipt(
            pending.ActionInstanceId,
            CombatActionScheduleStatus.Queued,
            null,
            "The current action is committed or the combination is not declared compatible.");
    }

    private void AdvanceActiveActionsToCurrentTick()
    {
        foreach (var combatantId in _combatants.Keys.OrderBy(id => id.Value))
        {
            if (_inactiveCombatants.Contains(combatantId))
                continue;

            var active = _activeActions[combatantId];
            for (var index = 0; index < active.Count; index++)
            {
                var current = active[index];
                active[index] = current with
                {
                    Execution = current.Execution.AdvanceTo(_currentTick)
                };
            }

            active.RemoveAll(action =>
                action.Execution.Phase is CombatActionPhase.Completed or CombatActionPhase.Cancelled);
        }
    }

    private void ProcessAllPending()
    {
        foreach (var combatantId in _combatants.Keys.OrderBy(id => id.Value))
            ProcessPending(combatantId, _combatants[combatantId]);
    }

    private void ProcessPending(EntityId combatantId, CombatantRole role)
    {
        if (_inactiveCombatants.Contains(combatantId))
            return;

        var queue = _pendingActions[combatantId];
        while (queue.Count > 0)
        {
            var pending = queue.Peek();
            var receipt = TryStart(combatantId, role, pending);
            if (receipt.Status == CombatActionScheduleStatus.Queued)
                return;

            queue.Dequeue();
        }
    }

    private bool IsPlayerCancellationAllowed(ScheduledAction action)
    {
        if (action.Kind is CombatScheduledActionKind.Dodge or CombatScheduledActionKind.Jump)
            return false;

        return action.Execution.TryCancelAt(_currentTick, out _);
    }

    private static bool CanCoexist(ScheduledAction existing, PendingAction incoming)
    {
        // Compatibility belongs to the action that is allowed to overlap the
        // movement state. Evaluate both submission orders symmetrically.
        if (existing.Kind == CombatScheduledActionKind.Dodge)
        {
            return incoming.Kind == CombatScheduledActionKind.Offensive &&
                   incoming.Concurrency.IsDodgeCompatible;
        }

        if (incoming.Kind == CombatScheduledActionKind.Dodge)
        {
            return existing.Kind == CombatScheduledActionKind.Offensive &&
                   existing.Concurrency.IsDodgeCompatible;
        }

        if (existing.Kind == CombatScheduledActionKind.Jump)
        {
            return (incoming.Kind is CombatScheduledActionKind.Offensive
                    or CombatScheduledActionKind.Block
                    or CombatScheduledActionKind.Ability
                    or CombatScheduledActionKind.CombatArt) &&
                   incoming.Concurrency.IsAirCompatible;
        }

        if (incoming.Kind == CombatScheduledActionKind.Jump)
        {
            return (existing.Kind is CombatScheduledActionKind.Offensive
                    or CombatScheduledActionKind.Block
                    or CombatScheduledActionKind.Ability
                    or CombatScheduledActionKind.CombatArt) &&
                   existing.Concurrency.IsAirCompatible;
        }

        if (existing.Kind == CombatScheduledActionKind.Run)
        {
            return (incoming.Kind is CombatScheduledActionKind.Offensive
                    or CombatScheduledActionKind.Ability
                    or CombatScheduledActionKind.CombatArt
                    or CombatScheduledActionKind.Consumable) &&
                   incoming.Concurrency.IsRunCompatible;
        }

        if (incoming.Kind == CombatScheduledActionKind.Run)
        {
            return (existing.Kind is CombatScheduledActionKind.Offensive
                    or CombatScheduledActionKind.Ability
                    or CombatScheduledActionKind.CombatArt
                    or CombatScheduledActionKind.Consumable) &&
                   existing.Concurrency.IsRunCompatible;
        }

        return false;
    }

    private static string? GetProhibitedCombinationReason(
        IReadOnlyList<ScheduledAction> active,
        PendingAction incoming)
    {
        if (incoming.Kind == CombatScheduledActionKind.Consumable)
        {
            if (active.Any(action => action.Kind != CombatScheduledActionKind.Run))
                return "Consumables cannot overlap offensive or defensive actions, Dodge or Jump.";

            if (active.Any(action => action.Kind == CombatScheduledActionKind.Run) &&
                !incoming.Concurrency.IsRunCompatible)
                return "This consumable is not declared compatible with running.";
        }

        if (active.Any(action => action.Kind == CombatScheduledActionKind.Dodge) &&
            (incoming.Kind is CombatScheduledActionKind.Block
                or CombatScheduledActionKind.Jump
                or CombatScheduledActionKind.Ability
                or CombatScheduledActionKind.CombatArt))
        {
            return "Block, Jump, abilities and combat arts cannot execute during Dodge.";
        }

        return null;
    }

    private void StartAction(EntityId combatantId, List<ScheduledAction> active, PendingAction pending)
    {
        active.Add(new ScheduledAction(
            pending.ActionInstanceId,
            pending.Kind,
            CombatActionExecution.Start(pending.Definition, _currentTick),
            pending.Concurrency)
        {
            CombatantId = combatantId
        });
    }

    private void EnsureRegistered(EntityId combatantId)
    {
        if (!_combatants.ContainsKey(combatantId))
            throw new KeyNotFoundException($"Combatant '{combatantId}' is not registered in this encounter.");
    }

    private static CombatScheduledActionSnapshot ToSnapshot(ScheduledAction action) =>
        new(
            action.ActionInstanceId,
            action.CombatantId,
            action.Kind,
            action.Execution,
            action.Concurrency);

    private sealed record PendingAction(
        long ActionInstanceId,
        CombatScheduledActionKind Kind,
        CombatActionTimelineDefinition Definition,
        CombatActionConcurrencyProfile Concurrency);

    private sealed record ScheduledAction(
        long ActionInstanceId,
        CombatScheduledActionKind Kind,
        CombatActionExecution Execution,
        CombatActionConcurrencyProfile Concurrency)
    {
        public EntityId CombatantId { get; init; }
    }
}
