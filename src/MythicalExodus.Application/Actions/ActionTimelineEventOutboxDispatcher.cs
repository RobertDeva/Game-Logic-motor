using MythicalExodus.Domain.Actions;

namespace MythicalExodus.Application.Actions;

/// <summary>
/// Consumes every marker emitted by one action as a single transaction.
/// Implementations must commit all effects atomically and deduplicate retries by event sequence.
/// The method must return only after the durable commit succeeds.
/// </summary>
public interface IActionTimelineEventBatchConsumer
{
    void Commit(ActionTimelineEventBatch batch);
}

/// <summary>
/// Delivers durable action-event batches and acknowledges each batch only after
/// its consumer confirms a complete durable commit. Delivery is at least once.
/// </summary>
public sealed class ActionTimelineEventOutboxDispatcher
{
    private readonly ActionExecutionRuntime _runtime;
    private readonly IActionTimelineEventBatchConsumer _consumer;

    public ActionTimelineEventOutboxDispatcher(
        ActionExecutionRuntime runtime,
        IActionTimelineEventBatchConsumer consumer)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _consumer = consumer ?? throw new ArgumentNullException(nameof(consumer));
    }

    /// <summary>
    /// Processes pending action batches in deterministic order. If a consumer fails,
    /// its batch remains pending and later batches are not delivered in this pass.
    /// Earlier successful batches remain acknowledged.
    /// </summary>
    public int DispatchPending()
    {
        var batches = _runtime.GetPendingEventBatches();
        var committed = 0;

        foreach (var batch in batches)
        {
            _consumer.Commit(batch);
            _runtime.AcknowledgeEvents(batch.Events.Select(item => item.Sequence).ToArray());
            committed++;
        }

        return committed;
    }
}
