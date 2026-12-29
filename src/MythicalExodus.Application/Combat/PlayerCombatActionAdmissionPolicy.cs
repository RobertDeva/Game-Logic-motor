using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>One player combatant's externally owned pending command state.</summary>
public sealed record PlayerCombatantAdmissionState(
    Guid CombatantId,
    CombatSchedulerActionState? PendingAttack,
    CombatSchedulerActionState? PendingCommand);

/// <summary>Durable state for COMBAT-010 player admission policies.</summary>
public sealed record PlayerCombatActionAdmissionPolicyState(
    IReadOnlyList<PlayerCombatantAdmissionState> Combatants);

/// <summary>
/// Implements COMBAT-010 outside the shared encounter scheduler:
/// one replaceable pending attack, one latest non-offensive command, command
/// priority over attacks, and no automatic admission from the scheduler itself.
/// </summary>
public sealed class PlayerCombatActionAdmissionPolicy
{
    private sealed class ActorState
    {
        public CombatSchedulerActionState? PendingAttack { get; set; }
        public CombatSchedulerActionState? PendingCommand { get; set; }
    }

    private readonly CombatEncounterActionScheduler _scheduler;
    private readonly CombatActionInputRouter _router;
    private readonly Dictionary<EntityId, ActorState> _actors = [];

    public PlayerCombatActionAdmissionPolicy(CombatEncounterActionScheduler scheduler)
    {
        _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
        _router = new CombatActionInputRouter(scheduler);
    }

    public static PlayerCombatActionAdmissionPolicy Restore(
        CombatEncounterActionScheduler scheduler,
        PlayerCombatActionAdmissionPolicyState? state)
    {
        var policy = new PlayerCombatActionAdmissionPolicy(scheduler);
        if (state is null)
            return policy;

        ArgumentNullException.ThrowIfNull(state.Combatants);
        var schedulerState = scheduler.CaptureState();
        var actionIds = schedulerState.ActiveActions.Select(action => action.ActionInstanceId).ToHashSet();
        var restoredReservations = new List<long>();
        foreach (var actor in state.Combatants)
        {
            if (actor is null || actor.CombatantId == Guid.Empty)
                throw new InvalidDataException("The player admission-policy snapshot contains an invalid combatant.");
            var actorId = new EntityId(actor.CombatantId);
            if (!scheduler.IsRegistered(actorId) ||
                scheduler.GetCombatantRole(actorId) != CombatantRole.Player ||
                !policy._actors.TryAdd(actorId, new ActorState()))
                throw new InvalidDataException("The player admission-policy snapshot references an unregistered, non-player, or duplicated combatant.");

            ValidatePending(actor.PendingAttack, CombatScheduledActionKind.Offensive, schedulerState.NextActionInstanceId, actionIds);
            ValidatePending(actor.PendingCommand, null, schedulerState.NextActionInstanceId, actionIds);
            if ((actor.PendingAttack is not null && actor.PendingAttack.CombatantId != actor.CombatantId) ||
                (actor.PendingCommand is not null && actor.PendingCommand.CombatantId != actor.CombatantId))
                throw new InvalidDataException("A pending player intent belongs to a different combatant.");
            if (actor.PendingCommand?.Kind == CombatScheduledActionKind.Offensive)
                throw new InvalidDataException("An offensive action cannot occupy the non-offensive command slot.");

            policy._actors[actorId].PendingAttack = actor.PendingAttack;
            policy._actors[actorId].PendingCommand = actor.PendingCommand;
            if (actor.PendingAttack is not null)
                restoredReservations.Add(actor.PendingAttack.ActionInstanceId);
            if (actor.PendingCommand is not null)
                restoredReservations.Add(actor.PendingCommand.ActionInstanceId);
        }

        foreach (var reservedId in restoredReservations.Order())
            scheduler.EnsureReservedActionInstanceId(reservedId);

        return policy;
    }

    private static void ValidatePending(
        CombatSchedulerActionState? action,
        CombatScheduledActionKind? expectedKind,
        long nextActionInstanceId,
        ISet<long> actionIds)
    {
        if (action is null)
            return;
        if (action.ActionInstanceId <= 0 || action.ActionInstanceId >= nextActionInstanceId || action.CombatantId == Guid.Empty ||
            !Enum.IsDefined(action.Kind) || action.StartedAtTick is not null ||
            action.CurrentTick is not null || string.IsNullOrWhiteSpace(action.ActionId) ||
            action.Concurrency is null || !actionIds.Add(action.ActionInstanceId) ||
            (expectedKind is not null && action.Kind != expectedKind))
            throw new InvalidDataException("The player admission-policy snapshot contains an invalid or duplicated pending intent.");

        CombatEncounterActionScheduler.ValidatePendingActionState(action);
    }

    public PlayerCombatActionAdmissionPolicyState CaptureState() =>
        new(_actors.OrderBy(pair => pair.Key.Value)
            .Select(pair => new PlayerCombatantAdmissionState(
                pair.Key.Value, pair.Value.PendingAttack, pair.Value.PendingCommand))
            .ToArray());

    public int GetPendingAttackCount(EntityId combatantId) =>
        GetActor(combatantId).PendingAttack is null ? 0 : 1;

    public bool HasPendingCommand(EntityId combatantId) =>
        GetActor(combatantId).PendingCommand is not null;

    public void DiscardForCombatant(EntityId combatantId)
    {
        if (!_actors.Remove(combatantId, out var actor))
            return;
        if (actor.PendingAttack is { } attack)
            _scheduler.ReleaseReservedActionInstanceId(attack.ActionInstanceId);
        if (actor.PendingCommand is { } command)
            _scheduler.ReleaseReservedActionInstanceId(command.ActionInstanceId);
    }

    public CombatActionScheduleReceipt Submit(
        CombatActionRequest request,
        CombatScheduledActionKind kind,
        CombatActionTimelineDefinition timeline,
        CombatActionConcurrencyProfile? concurrency = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(timeline);
        if (request.ActionId != timeline.ActionId)
            throw new ArgumentException("The command action identifier must match its authored timeline.", nameof(timeline));
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        var actor = GetPlayerActor(request.ActorId);
        CombatActionScheduleReceipt receipt;

        using (_scheduler.SuppressStateChangedNotifications())
        {
            if (kind == CombatScheduledActionKind.Offensive && actor.PendingCommand is not null)
            {
                var actionId = _scheduler.ReserveActionInstanceId();
                SetPendingAttack(actor, CombatEncounterActionScheduler.CaptureAction(
                    actionId, request.ActorId, kind, timeline,
                    concurrency ?? new CombatActionConcurrencyProfile(), null, null));
                receipt = new CombatActionScheduleReceipt(
                    actionId, CombatActionScheduleStatus.Deferred, null,
                    "A higher-priority non-offensive player command is already pending.");
            }
            else
            {
                receipt = _router.Submit(request, kind, timeline, concurrency);
                ApplySubmissionResult(actor, request.ActorId, kind, timeline, concurrency, receipt);
            }
        }

        _scheduler.NotifyStateChanged();
        return receipt;
    }

    public CombatBlockInputSubmission SubmitBlockInput(
        EntityId combatantId,
        CombatBlockInputFrame input,
        CombatPerfectBlockWindow? perfectWindow,
        CombatActionTimelineDefinition blockTimeline,
        CombatActionConcurrencyProfile? concurrency = null)
    {
        var actor = GetPlayerActor(combatantId);
        CombatBlockInputSubmission submission;
        using (_scheduler.SuppressStateChangedNotifications())
        {
            submission = _router.SubmitBlockInput(
                combatantId, input, perfectWindow, blockTimeline, concurrency);
            if (submission.ScheduleReceipt is { } receipt)
                ApplySubmissionResult(
                    actor,
                    combatantId,
                    CombatScheduledActionKind.Block,
                    blockTimeline,
                    concurrency,
                    receipt);
        }

        if (submission.ScheduleReceipt is not null)
            _scheduler.NotifyStateChanged();
        return submission;
    }

    private void ApplySubmissionResult(
        ActorState actor,
        EntityId actorId,
        CombatScheduledActionKind kind,
        CombatActionTimelineDefinition timeline,
        CombatActionConcurrencyProfile? concurrency,
        CombatActionScheduleReceipt receipt)
    {
        if (receipt.Status == CombatActionScheduleStatus.Deferred)
        {
            var pending = CombatEncounterActionScheduler.CaptureAction(
                receipt.ActionInstanceId, actorId, kind, timeline,
                concurrency ?? new CombatActionConcurrencyProfile(), null, null);
            if (kind == CombatScheduledActionKind.Offensive)
            {
                SetPendingAttack(actor, pending);
            }
            else
            {
                SetPendingCommand(actor, pending);
                if ((kind is CombatScheduledActionKind.Block or CombatScheduledActionKind.Dodge) &&
                    _scheduler.GetActiveActions(actorId).Any(action =>
                        action.Kind == CombatScheduledActionKind.Offensive &&
                        !action.Execution.IsCancellableAt(_scheduler.CurrentTick)))
                {
                    // COMBAT-010-F: defense received after the attack's valid
                    // cancellation window supersedes and discards the queued attack.
                    SetPendingAttack(actor, null);
                }
            }

            return;
        }

        if (kind == CombatScheduledActionKind.Offensive)
            SetPendingAttack(actor, null);
        else
            SetPendingCommand(actor, null);

        var actionStarted = receipt.Status is
            CombatActionScheduleStatus.Started or
            CombatActionScheduleStatus.StartedConcurrently or
            CombatActionScheduleStatus.Replaced;
        if (actionStarted &&
            (receipt.Status == CombatActionScheduleStatus.Replaced ||
             (kind is CombatScheduledActionKind.Ability or CombatScheduledActionKind.CombatArt) ||
             IsDefensive(kind) || IsMovement(kind)))
        {
            SetPendingAttack(actor, null);
        }
    }

    /// <summary>
    /// Retries this policy's own retained intents after the scheduler has advanced.
    /// Non-offensive commands are considered before attacks. Deferred intents remain
    /// in this policy; the scheduler never retains them.
    /// </summary>
    public void ProcessAtCurrentInstant()
    {
        var changed = false;
        using (_scheduler.SuppressStateChangedNotifications())
        {
            foreach (var pair in _actors.OrderBy(pair => pair.Key.Value).ToArray())
            {
                var actorId = pair.Key;
                var actor = pair.Value;
                if (!_scheduler.IsRegistered(actorId))
                    throw new InvalidDataException("A player admission policy references a combatant that is no longer registered.");
                if (!_scheduler.IsCombatantActive(actorId))
                    continue;

                if (actor.PendingCommand is { } command)
                {
                    var receipt = _scheduler.TryStartRetainedAction(command);
                    if (receipt.Status == CombatActionScheduleStatus.Deferred)
                        continue;

                    SetPendingCommand(actor, null);
                    changed = true;
                    if (receipt.Status is CombatActionScheduleStatus.Started or
                        CombatActionScheduleStatus.StartedConcurrently or CombatActionScheduleStatus.Replaced)
                    {
                        if (receipt.Status == CombatActionScheduleStatus.Replaced ||
                            (command.Kind is CombatScheduledActionKind.Ability or CombatScheduledActionKind.CombatArt) ||
                            IsDefensive(command.Kind) || IsMovement(command.Kind))
                            SetPendingAttack(actor, null);
                    }
                }

                if (actor.PendingAttack is not { } attack)
                    continue;

                var attackReceipt = _scheduler.TryStartRetainedAction(attack);
                if (attackReceipt.Status == CombatActionScheduleStatus.Deferred)
                    continue;

                SetPendingAttack(actor, null);
                changed = true;
            }
        }

        if (changed)
            _scheduler.NotifyStateChanged();
    }

    private void SetPendingAttack(ActorState actor, CombatSchedulerActionState? pending)
    {
        if (actor.PendingAttack is { } previous &&
            previous.ActionInstanceId != pending?.ActionInstanceId)
            _scheduler.ReleaseReservedActionInstanceId(previous.ActionInstanceId);
        actor.PendingAttack = pending;
    }

    private void SetPendingCommand(ActorState actor, CombatSchedulerActionState? pending)
    {
        if (actor.PendingCommand is { } previous &&
            previous.ActionInstanceId != pending?.ActionInstanceId)
            _scheduler.ReleaseReservedActionInstanceId(previous.ActionInstanceId);
        actor.PendingCommand = pending;
    }

    private ActorState GetActor(EntityId combatantId)
    {
        if (!_actors.TryGetValue(combatantId, out var actor))
            throw new KeyNotFoundException($"No player admission policy is registered for combatant '{combatantId}'.");
        return actor;
    }

    private ActorState GetPlayerActor(EntityId combatantId)
    {
        if (!_scheduler.IsRegistered(combatantId) ||
            _scheduler.GetCombatantRole(combatantId) != CombatantRole.Player)
            throw new InvalidOperationException("The player admission policy can only submit commands for a registered player combatant.");
        if (!_actors.TryGetValue(combatantId, out var actor))
        {
            actor = new ActorState();
            _actors.Add(combatantId, actor);
        }

        return actor;
    }

    private static bool IsDefensive(CombatScheduledActionKind kind) =>
        kind is CombatScheduledActionKind.Block or CombatScheduledActionKind.Dodge;

    private static bool IsMovement(CombatScheduledActionKind kind) =>
        kind is CombatScheduledActionKind.Dodge or
            CombatScheduledActionKind.Jump or
            CombatScheduledActionKind.Run or
            CombatScheduledActionKind.Traversal or
            CombatScheduledActionKind.HookTraversal;

}
