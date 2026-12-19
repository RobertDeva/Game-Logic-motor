using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Snapshot for the one-time compatibility policy that owns FIFO actions migrated
/// from scheduler checkpoints written before scheduler admission was made immediate.
/// New gameplay input must never be submitted to this policy.
/// </summary>
public sealed record LegacyQueuedCombatActionPolicyState(
    IReadOnlyList<CombatSchedulerActionState> PendingActions);

/// <summary>
/// Explicit, save-migration-only FIFO policy. It preserves the behavior of pending
/// actions already stored by older builds while keeping all new admission decisions
/// outside the encounter scheduler.
/// </summary>
public sealed class LegacyQueuedCombatActionCompatibilityPolicy
{
    private readonly Dictionary<EntityId, Queue<CombatSchedulerActionState>> _pending = [];

    public static LegacyQueuedCombatActionCompatibilityPolicy Restore(
        LegacyQueuedCombatActionPolicyState? state)
    {
        var policy = new LegacyQueuedCombatActionCompatibilityPolicy();
        if (state is null)
            return policy;

        ArgumentNullException.ThrowIfNull(state.PendingActions);
        var seenIds = new HashSet<long>();
        foreach (var action in state.PendingActions)
        {
            if (action is null || action.CombatantId == Guid.Empty ||
                action.ActionInstanceId <= 0 || !Enum.IsDefined(action.Kind) ||
                action.StartedAtTick is not null || action.CurrentTick is not null ||
                string.IsNullOrWhiteSpace(action.ActionId) || action.Concurrency is null ||
                !seenIds.Add(action.ActionInstanceId))
                throw new InvalidDataException("The migrated legacy admission-policy snapshot contains an invalid or duplicated pending action.");

            CombatEncounterActionScheduler.ValidatePendingActionState(action);

            var combatantId = new EntityId(action.CombatantId);
            if (!policy._pending.TryGetValue(combatantId, out var queue))
            {
                queue = new Queue<CombatSchedulerActionState>();
                policy._pending.Add(combatantId, queue);
            }

            queue.Enqueue(action);
        }

        return policy;
    }

    public LegacyQueuedCombatActionPolicyState CaptureState() =>
        new(_pending.OrderBy(pair => pair.Key.Value)
            .SelectMany(pair => pair.Value)
            .ToArray());

    public int GetPendingCount(EntityId combatantId) =>
        _pending.TryGetValue(combatantId, out var queue) ? queue.Count : 0;

    public void DiscardForCombatant(EntityId combatantId, CombatEncounterActionScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(scheduler);
        if (!_pending.Remove(combatantId, out var queue))
            return;
        foreach (var action in queue)
            scheduler.ReleaseReservedActionInstanceId(action.ActionInstanceId);
    }

    /// <summary>
    /// Retries only migrated legacy requests. A Deferred request remains owned by
    /// this policy; accepted or rejected requests leave the compatibility queue.
    /// </summary>
    public void ProcessAtCurrentInstant(CombatEncounterActionScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(scheduler);
        var changed = false;

        using (scheduler.SuppressStateChangedNotifications())
        {
            foreach (var combatantId in _pending.Keys.OrderBy(id => id.Value).ToArray())
            {
                var queue = _pending[combatantId];
                foreach (var pending in queue)
                    scheduler.EnsureReservedActionInstanceId(pending.ActionInstanceId);

                if (!scheduler.IsCombatantActive(combatantId))
                    continue;

                while (queue.Count > 0)
                {
                    var receipt = scheduler.TryStartRetainedAction(queue.Peek());
                    if (receipt.Status == CombatActionScheduleStatus.Deferred)
                        break;

                    var completed = queue.Dequeue();
                    scheduler.ReleaseReservedActionInstanceId(completed.ActionInstanceId);
                    changed = true;
                }

                if (queue.Count == 0)
                    _pending.Remove(combatantId);
            }
        }

        if (changed)
            scheduler.NotifyStateChanged();
    }
}
