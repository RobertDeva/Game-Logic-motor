using System.Text.Json.Serialization;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Application.Actions;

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
    Run = 7,
    Interaction = 8,
    Traversal = 9,
    HookTraversal = 10
}

/// <summary>
/// Content compatibility declarations for combinations that are explicitly
/// allowed by COMBAT-003/005. Unspecified combinations are not concurrent.
/// </summary>
public sealed record CombatActionConcurrencyProfile(
    bool IsAirCompatible = false,
    bool IsDodgeCompatible = false,
    bool IsRunCompatible = false,
    bool IsHookCompatible = false);

public enum CombatActionScheduleStatus
{
    Started = 0,
    StartedConcurrently = 1,
    Replaced = 2,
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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<CombatSchedulerActionState>? PendingActions = null);

/// <summary>
/// Deterministic combat adapter for encounter-specific admission and concurrency.
/// The shared ActionExecutionRuntime owns the logical clock and active execution
/// state; this adapter owns combatant roles, combat metadata and combat-specific
/// compatibility rules. It has no generic command queue. All times are integer ticks.
/// </summary>
public sealed class CombatEncounterActionScheduler
{
    private readonly Dictionary<EntityId, CombatantActionState> _combatants = [];
    private readonly ActionExecutionRuntime _runtime;
    private readonly ActionExecutionCoordinator _executionCoordinator;
    private int _stateChangedSuppressionDepth;

    public CombatEncounterActionScheduler(long initialTick = 0)
        : this(new ActionExecutionRuntime(initialTick))
    {
    }

    /// <summary>Uses a host-owned shared runtime so other temporal adapters can share its clock and executions.</summary>
    public CombatEncounterActionScheduler(ActionExecutionRuntime runtime)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _executionCoordinator = new ActionExecutionCoordinator(_runtime);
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

    /// <summary>Rehydrates an ID owned by a persisted external admission policy.</summary>
    public void RestoreReservedActionInstanceId(long actionInstanceId) =>
        _runtime.RestoreReservedInstanceId(actionInstanceId);

    /// <summary>Ensures an external policy's pending action retains its reserved identity.</summary>
    public void EnsureReservedActionInstanceId(long actionInstanceId) =>
        _runtime.EnsureReservedInstanceId(actionInstanceId);

    /// <summary>Releases an ID after its external pending action is discarded or replaced.</summary>
    public bool ReleaseReservedActionInstanceId(long actionInstanceId)
    {
        EnsureExternalMutationAllowed();
        return _runtime.ReleaseReservedInstanceId(actionInstanceId);
    }

    /// <summary>Reserves a stable action ID for an external policy-owned deferred intent.</summary>
    public long ReserveActionInstanceId()
    {
        EnsureExternalMutationAllowed();
        return _runtime.ReserveInstanceId();
    }

    /// <summary>
    /// Batches scheduler and external admission-policy mutations into one
    /// checkpoint notification. The caller must notify after updating its state.
    /// </summary>
    public IDisposable SuppressStateChangedNotifications()
    {
        _stateChangedSuppressionDepth++;
        return new StateChangedSuppression(this);
    }

    /// <summary>Publishes one checkpoint notification after an atomic policy transition.</summary>
    public void NotifyStateChanged() => RaiseStateChanged();

    private void RaiseStateChanged()
    {
        if (_stateChangedSuppressionDepth == 0)
            StateChanged?.Invoke();
    }

    private sealed class StateChangedSuppression(CombatEncounterActionScheduler owner) : IDisposable
    {
        private CombatEncounterActionScheduler? _owner = owner;

        public void Dispose()
        {
            if (_owner is null)
                return;
            _owner._stateChangedSuppressionDepth--;
            _owner = null;
        }
    }

    public long CurrentTick => _runtime.CurrentTick;

    /// <summary>The shared generic runtime used by this combat adapter.</summary>
    /// <summary>
    /// Composition-root access to the neutral runtime. Gameplay input must still
    /// pass through the owning subsystem's admission policy, never directly here.
    /// </summary>
    public ActionExecutionRuntime SharedRuntime => _runtime;

    /// <summary>Returns unacknowledged generic timeline markers for the combat adapter to consume.</summary>
    public IReadOnlyList<ActionTimelineEventOccurrence> GetPendingTimelineEvents() =>
        _runtime.GetPendingEvents();

    /// <summary>Returns pending timeline markers grouped by action for atomic consumer processing.</summary>
    public IReadOnlyList<ActionTimelineEventBatch> GetPendingTimelineEventBatches() =>
        _runtime.GetPendingEventBatches();

    /// <summary>
    /// Acknowledges timeline markers only after the consumer has committed the
    /// complete pending marker group for each affected action.
    /// </summary>
    public void AcknowledgeTimelineEvents(IReadOnlyCollection<long> eventSequences)
    {
        EnsureExternalMutationAllowed();
        _runtime.AcknowledgeEvents(eventSequences);
        RaiseStateChanged();
    }

    /// <summary>Captures the generic clock, identity sequence and active executions independently of combat metadata.</summary>
    public ActionExecutionRuntimeState CaptureRuntimeState() => _runtime.CaptureState();

    public CombatEncounterActionSchedulerState CaptureState()
    {
        var combatants = _combatants.OrderBy(pair => pair.Key.Value)
            .Select(pair => new CombatSchedulerCombatantState(
                pair.Key.Value, pair.Value.Role, pair.Value.IsInactive)).ToArray();
        var active = _combatants.Keys.OrderBy(id => id.Value)
            .SelectMany(id => _combatants[id].ActiveActions.OrderBy(action => action.ActionInstanceId)
                .Select(action =>
                {
                    var execution = GetRuntimeExecution(action);
                    return CaptureAction(action.ActionInstanceId, id, action.Kind,
                        action.Definition, action.Concurrency,
                        execution.StartedAtTick, execution.CurrentTick);
                }))
            .ToArray();
        return new CombatEncounterActionSchedulerState(
            _runtime.CurrentTick, _runtime.CaptureState().NextInstanceId, combatants, active, PendingActions: null);
    }

    public static CombatEncounterActionScheduler RestoreState(CombatEncounterActionSchedulerState state) =>
        RestoreStateCore(state, sharedRuntimeState: null);

    /// <summary>Restores combat metadata over the host-restored generic action runtime.</summary>
    public static CombatEncounterActionScheduler RestoreState(
        CombatEncounterActionSchedulerState state,
        ActionExecutionRuntimeState sharedRuntimeState) =>
        RestoreStateCore(state, sharedRuntimeState ?? throw new ArgumentNullException(nameof(sharedRuntimeState)));

    private static CombatEncounterActionScheduler RestoreStateCore(
        CombatEncounterActionSchedulerState state,
        ActionExecutionRuntimeState? sharedRuntimeState)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.CurrentTick < 0 || state.NextActionInstanceId <= 0 ||
            state.Combatants is null || state.ActiveActions is null)
            throw new InvalidDataException("The persisted action scheduler clock, sequence or collections are invalid.");

        ActionExecutionRuntime runtime;
        if (sharedRuntimeState is null)
        {
            runtime = new ActionExecutionRuntime(state.CurrentTick);
            runtime.RestoreNextInstanceId(state.NextActionInstanceId);
        }
        else
        {
            if (sharedRuntimeState.CurrentTick != state.CurrentTick ||
                sharedRuntimeState.NextInstanceId != state.NextActionInstanceId)
                throw new InvalidDataException("The generic runtime and combat adapter checkpoints disagree on clock or identity sequence.");

            var definitions = state.ActiveActions
                .GroupBy(item => item.ActionId, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => RestoreDefinition(group.First()), StringComparer.Ordinal);
            runtime = ActionExecutionRuntime.RestoreState(
                sharedRuntimeState,
                actionId => definitions.TryGetValue(actionId.Value, out var definition)
                    ? ToSharedDefinition(definition)
                    : throw new InvalidDataException($"No combat definition exists for shared action '{actionId}'."));
        }

        var scheduler = new CombatEncounterActionScheduler(runtime);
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
            if (sharedRuntimeState is null)
            {
                runtime.RestoreExecution(
                    id, item.ActionInstanceId, ToSharedDefinition(definition),
                    item.StartedAtTick.Value, item.CurrentTick.Value);
            }
            var genericExecution = runtime.GetActive(id).SingleOrDefault(active => active.InstanceId == item.ActionInstanceId);
            if (genericExecution is null ||
                genericExecution.Execution.Definition.ActionId.Value != item.ActionId ||
                genericExecution.Execution.StartedAtTick != item.StartedAtTick.Value ||
                genericExecution.Execution.CurrentTick != item.CurrentTick.Value)
                throw new InvalidDataException("The generic runtime and combat adapter active-action snapshots do not match.");
            var execution = CombatActionExecution.Start(definition, item.StartedAtTick.Value)
                .AdvanceTo(item.CurrentTick.Value);
            if (execution.Phase is CombatActionPhase.Completed or CombatActionPhase.Cancelled)
                throw new InvalidDataException("A completed or cancelled action cannot be restored as active.");
            scheduler._combatants[id].ActiveActions.Add(new ScheduledAction(
                item.ActionInstanceId, item.Kind, definition, item.Concurrency) { CombatantId = id });
        }

        if (state.PendingActions is { Count: > 0 })
            throw new InvalidDataException(
                "This scheduler snapshot contains legacy pending actions. Migrate them to an explicit actor admission policy before restoring the scheduler.");

        if (usedIds.Any(id => id >= state.NextActionInstanceId) ||
            runtime.CaptureState().ActiveExecutions.Count != usedIds.Count)
            throw new InvalidDataException("The persisted action scheduler sequence or generic active-execution set is inconsistent.");
        return scheduler;
    }

    private static ActionTimelineDefinition ToSharedDefinition(CombatActionTimelineDefinition definition)
    {
        // Contact windows remain combat metadata and are evaluated by the combat
        // projection. They are not generic events: no timeline event is queued unless
        // a real consumer has authored a corresponding synchronization marker.
        return new ActionTimelineDefinition(
            definition.ActionId,
            definition.DurationTicks,
            definition.RecoveryTicks,
            definition.ActivePhaseStartsAtTick,
            cancellationWindows: definition.CancellationWindows.Select(window =>
                new ActionTickWindow(window.OpensAtTick, window.ClosesAtTick)));
    }

    internal static CombatSchedulerActionState CaptureAction(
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

    /// <summary>
    /// Validates a policy-owned pending action's authored timeline while restoring
    /// its checkpoint, rather than deferring malformed-data failures until a later tick.
    /// </summary>
    internal static void ValidatePendingActionState(CombatSchedulerActionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.ActiveWindows is null || state.CancellationWindows is null || state.Concurrency is null)
            throw new InvalidDataException("A pending action must include valid concurrency metadata and its active and cancellation window collections.");

        try
        {
            _ = RestoreDefinition(state);
        }
        catch (Exception exception) when (exception is ArgumentException or
                                           NullReferenceException or
                                           IndexOutOfRangeException or
                                           OverflowException)
        {
            throw new InvalidDataException("A pending action contains an invalid authored timeline.", exception);
        }
    }

    public bool IsRegistered(EntityId combatantId) =>
        _combatants.ContainsKey(combatantId);

    public bool IsCombatantActive(EntityId combatantId)
    {
        EnsureRegistered(combatantId);
        return !_combatants[combatantId].IsInactive;
    }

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

        RaiseStateChanged();
    }

    /// <summary>Removes active executions when a combatant leaves the active encounter.</summary>
    public void SetCombatantActive(EntityId combatantId, bool isActive)
    {
        EnsureExternalMutationAllowed();
        EnsureRegistered(combatantId);
        if (isActive)
        {
            _combatants[combatantId].IsInactive = false;
            RaiseStateChanged();
            return;
        }

        _combatants[combatantId].IsInactive = true;
        _runtime.CancelAllForActor(combatantId);
        _combatants[combatantId].ActiveActions.Clear();
        RaiseStateChanged();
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
            _runtime.ReserveInstanceId(),
            kind,
            definition,
            concurrency ?? new CombatActionConcurrencyProfile());

        if (_combatants[combatantId].IsInactive)
        {
            RaiseStateChanged();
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
            RaiseStateChanged();
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Rejected,
                null,
                prohibitedReason);
        }

        var conflicts = _combatants[combatantId].ActiveActions
            .Where(existing => !CanCoexist(existing, pending))
            .ToArray();
        if (conflicts.Any(existing => existing.Kind != CombatScheduledActionKind.Offensive))
        {
            RaiseStateChanged();
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Deferred,
                null,
                "A committed non-attack action cannot be cancelled or replaced by player input.");
        }

        var result = TryStart(combatantId, role, pending);
        RaiseStateChanged();
        return result;
    }

    /// <summary>Advances active executions and removes completed actions. It never admits deferred requests.</summary>
    public IReadOnlyList<CombatScheduledActionSnapshot> AdvanceTo(long tick)
    {
        EnsureExternalMutationAllowed();
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        if (tick < _runtime.CurrentTick)
            throw new ArgumentOutOfRangeException(nameof(tick), "An encounter action scheduler cannot move backwards.");

        _runtime.AdvanceTo(tick);
        AdvanceActiveActionsToCurrentTick();

        RaiseStateChanged();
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

    public bool HasActiveAction(EntityId combatantId, CombatScheduledActionKind kind)
    {
        EnsureRegistered(combatantId);
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        return _combatants[combatantId].ActiveActions.Any(action => action.Kind == kind);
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
            existing.Definition.RootMotion is not null &&
            conflicts.All(conflict => conflict.ActionInstanceId != existing.ActionInstanceId));
        if (pending.Definition.RootMotion is not null && survivingRootMotion)
        {
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Deferred,
                null,
                "A combatant cannot execute multiple root-motion profiles simultaneously without an authored blending policy.");
        }

        if (conflicts.Length == 0)
        {
            var status = active.Count == 0
                ? CombatActionScheduleStatus.Started
                : CombatActionScheduleStatus.StartedConcurrently;
            StartAction(combatantId, active, pending);
            return new CombatActionScheduleReceipt(pending.ActionInstanceId, status, _runtime.CurrentTick);
        }

        if (role == CombatantRole.Player &&
            conflicts.All(existing =>
                existing.Kind == CombatScheduledActionKind.Offensive &&
                IsPlayerCancellationAllowed(existing)))
        {
            foreach (var conflict in conflicts)
            {
                if (!GetRuntimeExecution(conflict).IsCancellableAt(_runtime.CurrentTick))
                    throw new InvalidOperationException("A previously validated cancellation window became unavailable.");
                if (!_runtime.TryCancel(combatantId, conflict.ActionInstanceId))
                    throw new InvalidOperationException("The shared runtime could not cancel an execution approved by combat policy.");

                active.Remove(conflict);
            }

            StartAction(combatantId, active, pending);
            return new CombatActionScheduleReceipt(
                pending.ActionInstanceId,
                CombatActionScheduleStatus.Replaced,
                _runtime.CurrentTick);
        }

        return new CombatActionScheduleReceipt(
            pending.ActionInstanceId,
            CombatActionScheduleStatus.Deferred,
            null,
            "The current action is committed or the combination is not declared compatible.");
    }

    /// <summary>Starts one action retained by an external actor admission policy.</summary>
    public CombatActionScheduleReceipt TryStartRetainedAction(CombatSchedulerActionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidatePendingActionState(state);
        if (state.CombatantId == Guid.Empty || state.ActionInstanceId <= 0 ||
            state.StartedAtTick is not null || state.CurrentTick is not null ||
            !Enum.IsDefined(state.Kind))
            throw new InvalidDataException("A migrated pending action contains invalid identity or execution metadata.");

        var combatantId = new EntityId(state.CombatantId);
        if (!_combatants.TryGetValue(combatantId, out var combatant))
            throw new InvalidDataException("A migrated pending action references an unregistered combatant.");
        if (state.ActionInstanceId >= _runtime.CaptureState().NextInstanceId ||
            _combatants.Values.SelectMany(value => value.ActiveActions)
                .Any(action => action.ActionInstanceId == state.ActionInstanceId))
            throw new InvalidDataException("A migrated pending action has a duplicate or out-of-sequence action identifier.");

        EnsureExternalMutationAllowed();
        var pending = new PendingAction(
            state.ActionInstanceId, state.Kind, RestoreDefinition(state), state.Concurrency);
        if (combatant.IsInactive)
            return new CombatActionScheduleReceipt(state.ActionInstanceId, CombatActionScheduleStatus.Rejected, null,
                "The legacy action owner is inactive.");

        var receipt = TryStart(combatantId, combatant.Role, pending);
        RaiseStateChanged();
        return receipt;
    }

    private void AdvanceActiveActionsToCurrentTick()
    {
        foreach (var combatantId in _combatants.Keys.OrderBy(id => id.Value))
        {
            var active = _combatants[combatantId].ActiveActions;
            var runtimeIds = _runtime.GetActive(combatantId)
                .Select(execution => execution.InstanceId)
                .ToHashSet();
            active.RemoveAll(action => !runtimeIds.Contains(action.ActionInstanceId));
        }
    }

    private bool IsPlayerCancellationAllowed(ScheduledAction action)
    {
        if (action.Kind is CombatScheduledActionKind.Dodge or CombatScheduledActionKind.Jump)
            return false;

        return GetRuntimeExecution(action).IsCancellableAt(_runtime.CurrentTick);
    }

    private static bool CanCoexist(ScheduledAction existing, PendingAction incoming)
    {
        // An attack may overlap movement only when the movement is already
        // active before the attack request arrives. The reverse submission order
        // is intentionally not symmetric.
        if (existing.Kind == CombatScheduledActionKind.Dodge)
            return incoming.Kind == CombatScheduledActionKind.Offensive &&
                   incoming.Concurrency.IsDodgeCompatible;

        if (incoming.Kind == CombatScheduledActionKind.Dodge)
            return false;

        if (existing.Kind == CombatScheduledActionKind.Jump)
            return (incoming.Kind is CombatScheduledActionKind.Offensive
                    or CombatScheduledActionKind.Block
                    or CombatScheduledActionKind.Ability
                    or CombatScheduledActionKind.CombatArt) &&
                   incoming.Concurrency.IsAirCompatible;

        if (incoming.Kind == CombatScheduledActionKind.Jump)
            return (existing.Kind is CombatScheduledActionKind.Block
                    or CombatScheduledActionKind.Ability
                    or CombatScheduledActionKind.CombatArt) &&
                   existing.Concurrency.IsAirCompatible;

        if (existing.Kind == CombatScheduledActionKind.Run)
            return (incoming.Kind is CombatScheduledActionKind.Offensive
                    or CombatScheduledActionKind.Ability
                    or CombatScheduledActionKind.CombatArt
                    or CombatScheduledActionKind.Consumable) &&
                   incoming.Concurrency.IsRunCompatible;

        if (incoming.Kind == CombatScheduledActionKind.Run)
            return (existing.Kind is CombatScheduledActionKind.Ability
                    or CombatScheduledActionKind.CombatArt
                    or CombatScheduledActionKind.Consumable) &&
                   existing.Concurrency.IsRunCompatible;

        if (existing.Kind == CombatScheduledActionKind.HookTraversal)
            return incoming.Kind == CombatScheduledActionKind.Offensive &&
                   incoming.Concurrency.IsHookCompatible;

        if (incoming.Kind == CombatScheduledActionKind.HookTraversal)
            return false;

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
        _executionCoordinator.StartAdmitted(
            new ActionExecutionRequest(combatantId, ToSharedDefinition(pending.Definition)),
            pending.ActionInstanceId);
        active.Add(new ScheduledAction(
            pending.ActionInstanceId,
            pending.Kind,
            pending.Definition,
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

    private CombatActionExecution GetCombatExecution(ScheduledAction action)
    {
        var runtimeExecution = GetRuntimeExecution(action);
        return CombatActionExecution.Start(action.Definition, runtimeExecution.StartedAtTick)
            .AdvanceTo(runtimeExecution.CurrentTick);
    }

    private ActionExecution GetRuntimeExecution(ScheduledAction action) =>
        _runtime.GetActive(action.CombatantId)
            .Single(execution => execution.InstanceId == action.ActionInstanceId)
            .Execution;

    private CombatScheduledActionSnapshot ToSnapshot(ScheduledAction action) =>
        new(
            action.ActionInstanceId,
            action.CombatantId,
            action.Kind,
            GetCombatExecution(action),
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
    }

    private sealed record PendingAction(
        long ActionInstanceId,
        CombatScheduledActionKind Kind,
        CombatActionTimelineDefinition Definition,
        CombatActionConcurrencyProfile Concurrency);

    private sealed record ScheduledAction(
        long ActionInstanceId,
        CombatScheduledActionKind Kind,
        CombatActionTimelineDefinition Definition,
        CombatActionConcurrencyProfile Concurrency)
    {
        public EntityId CombatantId { get; init; }
    }
}
