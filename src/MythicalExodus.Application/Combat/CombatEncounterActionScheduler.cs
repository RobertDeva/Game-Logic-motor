using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Actions;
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
    Rejected = 4,
    Deferred = 5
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

public sealed record CombatSchedulerCombatantState(Guid CombatantId, CombatantRole Role, bool IsInactive);
public sealed record CombatSchedulerRootMotionKeyframeState(int Tick, decimal X, decimal Y, decimal Z);
public sealed record CombatSchedulerActionState(
    long ActionInstanceId, Guid CombatantId, CombatScheduledActionKind Kind, string ActionId,
    int DurationTicks, int RecoveryTicks, int ActivePhaseStartsAtTick,
    int[][] ActiveWindows, int[][] CancellationWindows,
    CombatSchedulerRootMotionKeyframeState[]? RootMotion,
    CombatActionConcurrencyProfile Concurrency, long? StartedAtTick, long? CurrentTick);
public sealed record CombatEncounterActionSchedulerState(
    long CurrentTick, long NextActionInstanceId,
    IReadOnlyList<CombatSchedulerCombatantState> Combatants,
    IReadOnlyList<CombatSchedulerActionState> ActiveActions,
    IReadOnlyList<CombatSchedulerActionState> PendingActions);

/// <summary>
/// Deterministic encounter-level scheduler for concurrent action timelines.
/// It owns action execution and ordering, not movement, geometry, animation or
/// impact resolution. All times are integer simulation ticks.
/// </summary>
public sealed class CombatEncounterActionScheduler
{
    private readonly Dictionary<EntityId, CombatantActionState> _combatants = [];

    private long _currentTick;
    private long _nextActionInstanceId = 1;

    public CombatEncounterActionScheduler(long initialTick = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialTick);
        _currentTick = initialTick;
    }

    public event Action? StateChanged;
    private Func<bool>? _externalMutationAllowed;

    public void SetExternalMutationGuard(Func<bool> isAllowed) =>
        _externalMutationAllowed = isAllowed ?? throw new ArgumentNullException(nameof(isAllowed));

    private void EnsureExternalMutationAllowed()
    {
        if (_externalMutationAllowed is not null && !_externalMutationAllowed())
            throw new InvalidOperationException("The action scheduler is locked while a durable combat tick is pending.");
    }

    public long CurrentTick => _currentTick;

    public CombatEncounterActionSchedulerState CaptureState()
    {
        var combatants = _combatants.OrderBy(pair => pair.Key.Value)
            .Select(pair => new CombatSchedulerCombatantState(
                pair.Key.Value, pair.Value.Role, pair.Value.IsInactive)).ToArray();
        var active = _combatants.Keys.OrderBy(id => id.Value)
            .SelectMany(id => _combatants[id].ActiveActions.OrderBy(action => action.ActionInstanceId)
                .Select(action => CaptureAction(action.ActionInstanceId, id, action.Kind,
                    action.Execution.Definition, action.Concurrency,
                    action.Execution.StartedAtTick, action.Execution.CurrentTick)))
            .ToArray();
        var pending = _combatants.Keys.OrderBy(id => id.Value)
            .SelectMany(id => _combatants[id].PendingActions.Select(action => CaptureAction(
                action.ActionInstanceId, id, action.Kind, action.Definition, action.Concurrency, null, null)))
            .ToArray();
        return new CombatEncounterActionSchedulerState(_currentTick, _nextActionInstanceId, combatants, active, pending);
    }

    public static CombatEncounterActionScheduler RestoreState(CombatEncounterActionSchedulerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.CurrentTick < 0 || state.NextActionInstanceId <= 0)
            throw new InvalidDataException("The persisted action scheduler clock or sequence is invalid.");
        var scheduler = new CombatEncounterActionScheduler(state.CurrentTick);
        foreach (var combatant in state.Combatants.OrderBy(item => item.CombatantId))
        {
            if (combatant.CombatantId == Guid.Empty || !Enum.IsDefined(combatant.Role))
                throw new InvalidDataException("The persisted action scheduler contains an invalid combatant.");
            var id = new EntityId(combatant.CombatantId);
            scheduler.RegisterCombatant(id, combatant.Role);
            if (combatant.IsInactive)
                scheduler.SetCombatantActive(id, false);
        }

        var usedIds = new HashSet<long>();
        foreach (var item in state.ActiveActions)
        {
            var id = new EntityId(item.CombatantId);
            if (!scheduler._combatants.ContainsKey(id) || item.StartedAtTick is null || item.CurrentTick is null ||
                item.StartedAtTick > item.CurrentTick || item.CurrentTick > state.CurrentTick ||
                !usedIds.Add(item.ActionInstanceId))
                throw new InvalidDataException("The persisted action scheduler contains an invalid active action.");
            var definition = RestoreDefinition(item);
            var execution = CombatActionExecution.Start(definition, item.StartedAtTick.Value)
                .AdvanceTo(item.CurrentTick.Value);
            if (execution.Phase is CombatActionPhase.Completed or CombatActionPhase.Cancelled)
                throw new InvalidDataException("A completed or cancelled action cannot be restored as active.");
            scheduler._combatants[id].ActiveActions.Add(new ScheduledAction(
                item.ActionInstanceId, item.Kind, execution, item.Concurrency) { CombatantId = id });
        }

        foreach (var item in state.PendingActions)
        {
            var id = new EntityId(item.CombatantId);
            if (!scheduler._combatants.ContainsKey(id) || item.StartedAtTick is not null || item.CurrentTick is not null ||
                !usedIds.Add(item.ActionInstanceId))
                throw new InvalidDataException("The persisted action scheduler contains an invalid pending action.");
            scheduler._combatants[id].PendingActions.Enqueue(new PendingAction(
                item.ActionInstanceId, item.Kind, RestoreDefinition(item), item.Concurrency));
        }

        if (usedIds.Any(id => id >= state.NextActionInstanceId))
            throw new InvalidDataException("The persisted action scheduler sequence does not exceed every restored action ID.");
        scheduler._nextActionInstanceId = state.NextActionInstanceId;
        return scheduler;
    }

    private static CombatSchedulerActionState CaptureAction(
        long actionId, EntityId combatantId, CombatScheduledActionKind kind,
        CombatActionTimelineDefinition definition, CombatActionConcurrencyProfile concurrency,
        long? startedAt, long? currentTick)
    {
        var root = definition.RootMotion?.Keyframes.Select(key => new CombatSchedulerRootMotionKeyframeState(
            key.Tick, key.CumulativeDisplacement.X, key.CumulativeDisplacement.Y, key.CumulativeDisplacement.Z)).ToArray();
        return new CombatSchedulerActionState(actionId, combatantId.Value, kind, definition.ActionId.Value,
            definition.DurationTicks, definition.RecoveryTicks, definition.ActivePhaseStartsAtTick,
            definition.ActiveWindows.Select(window => new[] { window.OpensAtTick, window.ClosesAtTick }).ToArray(),
            definition.CancellationWindows.Select(window => new[] { window.OpensAtTick, window.ClosesAtTick }).ToArray(),
            root, concurrency, startedAt, currentTick);
    }

    private static CombatActionTimelineDefinition RestoreDefinition(CombatSchedulerActionState state)
    {
        var active = state.ActiveWindows.Select(window => new CombatActionTickWindow(window[0], window[1])).ToArray();
        var cancellation = state.CancellationWindows.Select(window => new CombatActionTickWindow(window[0], window[1])).ToArray();
        CombatRootMotionProfile? root = state.RootMotion is null ? null : new CombatRootMotionProfile(
            state.RootMotion.Select(key => new CombatRootMotionKeyframe(
                key.Tick, new CombatVector3(key.X, key.Y, key.Z))));
        return new CombatActionTimelineDefinition(new ActionId(state.ActionId), state.DurationTicks,
            state.RecoveryTicks, active, cancellation, state.ActivePhaseStartsAtTick, root);
    }

    public bool IsRegistered(EntityId combatantId) =>
        _combatants.ContainsKey(combatantId);

    public CombatantRole GetCombatantRole(EntityId combatantId)
    {
        if (!_combatants.TryGetValue(combatantId, out var state))
            throw new KeyNotFoundException($"Combatant '{combatantId}' is not registered in this encounter.");
        return state.Role;
    }

    public void RegisterCombatant(EntityId combatantId, CombatantRole role)
    {
        EnsureExternalMutationAllowed();
        if (combatantId.IsEmpty)
            throw new ArgumentException("A combatant requires a valid entity identifier.", nameof(combatantId));
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role));
        if (!_combatants.TryAdd(combatantId, new CombatantActionState(role)))
            throw new InvalidOperationException($"Combatant '{combatantId}' is already registered.");

        StateChanged?.Invoke();
    }

    /// <summary>
    /// Removes a combatant's actions and pending requests when it leaves the
    /// active encounter. Re-activation starts with no inherited actions.
    /// </summary>
    public void SetCombatantActive(EntityId combatantId, bool isActive)
    {
        EnsureExternalMutationAllowed();
        EnsureRegistered(combatantId);
        if (isActive)
        {
            _combatants[combatantId].IsInactive = false;
            StateChanged?.Invoke();
            return;
        }

        _combatants[combatantId].IsInactive = true;
        _combatants[combatantId].ActiveActions.Clear();
        _combatants[combatantId].PendingActions.Clear();
        StateChanged?.Invoke();
    }

    /// <summary>
    /// Legacy queued submission retained temporarily for existing encounter
    /// consumers and save compatibility. New input/admission policies should use
    /// TryScheduleImmediately and retain any deferred intent outside the scheduler.
    /// </summary>
    public CombatActionScheduleReceipt Schedule(
        EntityId combatantId,
        CombatScheduledActionKind kind,
        CombatActionTimelineDefinition definition,
        CombatActionConcurrencyProfile? concurrency = null)
    {
        if (!_combatants.TryGetValue(combatantId, out var combatantState))
            throw new KeyNotFoundException($"Combatant '{combatantId}' is not registered in this encounter.");
        var role = combatantState.Role;
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        ArgumentNullException.ThrowIfNull(definition);

        EnsureExternalMutationAllowed();
        var profile = concurrency ?? new CombatActionConcurrencyProfile();
        var pending = new PendingAction(
            _nextActionInstanceId++,
            kind,
            definition,
            profile);

        if (_combatants[combatantId].IsInactive)
        {
            StateChanged?.Invoke();
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Rejected,
                null,
                "The combatant is not active in this encounter.");
        }

        var prohibitedReason = GetProhibitedCombinationReason(
            _combatants[combatantId].ActiveActions,
            pending);
        if (prohibitedReason is not null)
        {
            StateChanged?.Invoke();
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Rejected,
                null,
                prohibitedReason);
        }

        var queue = _combatants[combatantId].PendingActions;
        if (queue.Count > 0)
        {
            queue.Enqueue(pending);
            StateChanged?.Invoke();
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Queued,
                null,
                "An earlier action request is still waiting.");
        }

        var receipt = TryStart(combatantId, role, pending);
        if (receipt.Status == CombatActionScheduleStatus.Queued)
            queue.Enqueue(pending);
        StateChanged?.Invoke();
        return receipt;
    }

    /// <summary>
    /// Attempts immediate admission without retaining a deferred request.
    /// A Deferred receipt leaves ownership with the calling actor policy, which
    /// decides whether to retry, replace, retain or discard the intent. This
    /// contract is actor-neutral and applies equally to players and AI-controlled actors.
    /// </summary>
    public CombatActionScheduleReceipt TryScheduleImmediately(
        EntityId combatantId,
        CombatScheduledActionKind kind,
        CombatActionTimelineDefinition definition,
        CombatActionConcurrencyProfile? concurrency = null)
    {
        if (!_combatants.TryGetValue(combatantId, out var combatantState))
            throw new KeyNotFoundException($"Combatant '{combatantId}' is not registered in this encounter.");
        var role = combatantState.Role;
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        ArgumentNullException.ThrowIfNull(definition);

        EnsureExternalMutationAllowed();
        var pending = new PendingAction(
            _nextActionInstanceId++,
            kind,
            definition,
            concurrency ?? new CombatActionConcurrencyProfile());

        if (_combatants[combatantId].IsInactive)
        {
            StateChanged?.Invoke();
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Rejected,
                null,
                "The combatant is not active in this encounter.");
        }

        if (_combatants[combatantId].PendingActions.Count > 0)
        {
            StateChanged?.Invoke();
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Deferred,
                null,
                "An internal action request is already waiting in the encounter FIFO queue.");
        }

        var conflicts = _combatants[combatantId].ActiveActions
            .Where(existing => !CanCoexist(existing, pending))
            .ToArray();
        if (conflicts.Any(existing => existing.Kind != CombatScheduledActionKind.Offensive))
        {
            StateChanged?.Invoke();
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Deferred,
                null,
                "A committed non-attack action cannot be cancelled or replaced by player input.");
        }

        var result = TryStart(combatantId, role, pending);
        if (result.Status == CombatActionScheduleStatus.Queued)
            result = result with { Status = CombatActionScheduleStatus.Deferred };

        StateChanged?.Invoke();
        return result;
    }

    /// <summary>
    /// Advances every active action to the same logical instant and removes
    /// completed executions. Legacy queued requests are still processed here
    /// during the compatibility transition; this behavior is scheduled for removal.
    /// </summary>
    public IReadOnlyList<CombatScheduledActionSnapshot> AdvanceTo(long tick)
    {
        EnsureExternalMutationAllowed();
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        if (tick < _currentTick)
            throw new ArgumentOutOfRangeException(nameof(tick), "An encounter action scheduler cannot move backwards.");

        while (true)
        {
            var nextCompletionTick = _combatants.Values.Select(state => state.ActiveActions)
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

        StateChanged?.Invoke();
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
        return _combatants[combatantId].ActiveActions
            .OrderBy(action => action.ActionInstanceId)
            .Select(ToSnapshot)
            .ToArray();
    }

    public int GetPendingActionCount(EntityId combatantId)
    {
        EnsureRegistered(combatantId);
        return _combatants[combatantId].PendingActions.Count;
    }

    /// <summary>Returns whether an action of the requested kind is active or waiting in this combatant's FIFO queue.</summary>
    public bool HasActiveOrPendingAction(EntityId combatantId, CombatScheduledActionKind kind)
    {
        EnsureRegistered(combatantId);
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));

        return _combatants[combatantId].ActiveActions.Any(action => action.Kind == kind) ||
               _combatants[combatantId].PendingActions.Any(action => action.Kind == kind);
    }

    private CombatActionScheduleReceipt TryStart(
        EntityId combatantId,
        CombatantRole role,
        PendingAction pending)
    {
        var active = _combatants[combatantId].ActiveActions;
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
            if (_combatants[combatantId].IsInactive)
                continue;

            var active = _combatants[combatantId].ActiveActions;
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
            ProcessPending(combatantId, _combatants[combatantId].Role);
    }

    private void ProcessPending(EntityId combatantId, CombatantRole role)
    {
        if (_combatants[combatantId].IsInactive)
            return;

        var queue = _combatants[combatantId].PendingActions;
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

    /// <summary>
    /// Runtime state owned by one concrete combatant instance. Action executions
    /// and any transitional legacy requests cannot leak into another combatant.
    /// </summary>
    private sealed class CombatantActionState(CombatantRole role)
    {
        public CombatantRole Role { get; } = role;
        public bool IsInactive { get; set; }
        public List<ScheduledAction> ActiveActions { get; } = [];
        public Queue<PendingAction> PendingActions { get; } = new();
    }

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
