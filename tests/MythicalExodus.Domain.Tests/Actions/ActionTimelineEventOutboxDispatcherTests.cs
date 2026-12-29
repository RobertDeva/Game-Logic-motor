using MythicalExodus.Application.Actions;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Actions;

public sealed class ActionTimelineEventOutboxDispatcherTests
{
    [Fact]
    public void Dispatcher_acknowledges_a_complete_action_batch_only_after_consumer_commit()
    {
        var actor = EntityId.New();
        var definition = new ActionTimelineDefinition(
            new ActionId("world.open-door"),
            durationTicks: 8,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events:
            [
                new ActionTimelineEvent("door.unlock", 1),
                new ActionTimelineEvent("door.open", 3)
            ]);
        var runtime = new ActionExecutionRuntime();
        runtime.Start(actor, definition);
        runtime.AdvanceTo(4);
        var consumer = new RecordingConsumer();
        var dispatcher = new ActionTimelineEventOutboxDispatcher(runtime, consumer);

        var dispatched = dispatcher.DispatchPending();

        Assert.Equal(1, dispatched);
        var batch = Assert.Single(consumer.Committed);
        Assert.Equal(new[] { "door.unlock", "door.open" }, batch.Events.Select(item => item.Event.EventId));
        Assert.Empty(runtime.GetPendingEvents());
    }

    [Fact]
    public void Dispatcher_keeps_failed_batch_pending_and_does_not_deliver_later_batches()
    {
        var firstActor = EntityId.New();
        var secondActor = EntityId.New();
        var definition = new ActionTimelineDefinition(
            new ActionId("world.atomic-operation"),
            durationTicks: 8,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events: [new ActionTimelineEvent("world.effect", 1)]);
        var runtime = new ActionExecutionRuntime();
        runtime.Start(firstActor, definition);
        runtime.Start(secondActor, definition);
        runtime.AdvanceTo(2);
        var consumer = new RecordingConsumer { ShouldFail = true };
        var dispatcher = new ActionTimelineEventOutboxDispatcher(runtime, consumer);

        Assert.Throws<InvalidOperationException>(() => dispatcher.DispatchPending());

        Assert.Empty(consumer.Committed);
        Assert.Equal(2, runtime.GetPendingEventBatches().Count);
        Assert.Equal(2, runtime.GetPendingEvents().Count);
    }

    [Fact]
    public void Dispatcher_keeps_only_the_failed_and_later_batches_pending_after_a_partial_pass()
    {
        var definition = new ActionTimelineDefinition(
            new ActionId("world.partial-batch"),
            durationTicks: 5,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events: [new ActionTimelineEvent("world.effect", 1)]);
        var runtime = new ActionExecutionRuntime();
        runtime.Start(EntityId.New(), definition);
        runtime.Start(EntityId.New(), definition);
        runtime.Start(EntityId.New(), definition);
        runtime.AdvanceTo(2);
        var originalBatches = runtime.GetPendingEventBatches();
        var consumer = new RecordingConsumer { FailOnCall = 2 };
        var dispatcher = new ActionTimelineEventOutboxDispatcher(runtime, consumer);

        Assert.Throws<InvalidOperationException>(() => dispatcher.DispatchPending());

        Assert.Single(consumer.Committed);
        Assert.Equal(originalBatches[0].InstanceId, consumer.Committed[0].InstanceId);
        var remainingBatches = runtime.GetPendingEventBatches();
        Assert.Equal(
            originalBatches.Skip(1).Select(batch => batch.InstanceId),
            remainingBatches.Select(batch => batch.InstanceId));
        Assert.Equal(
            originalBatches.Skip(1).SelectMany(batch => batch.Events).Select(item => item.Sequence).Order(),
            runtime.GetPendingEvents().Select(item => item.Sequence).Order());
    }

    private sealed class RecordingConsumer : IActionTimelineEventBatchConsumer
    {
        public List<ActionTimelineEventBatch> Committed { get; } = [];
        public bool ShouldFail { get; init; }
        public int? FailOnCall { get; init; }
        private int _calls;

        public void Commit(ActionTimelineEventBatch batch)
        {
            _calls++;
            if (ShouldFail || _calls == FailOnCall)
                throw new InvalidOperationException("Simulated durable consumer failure.");

            Committed.Add(batch);
        }
    }
}
