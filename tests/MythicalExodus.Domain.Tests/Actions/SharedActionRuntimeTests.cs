using System.Text.Json;
using MythicalExodus.Application.Actions;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Actions;

public sealed class SharedActionRuntimeTests
{
    [Fact]
    public void Runtime_advances_independent_actor_executions_on_one_deterministic_clock()
    {
        var runtime = new ActionExecutionRuntime();
        var firstActor = EntityId.New();
        var secondActor = EntityId.New();
        var first = runtime.Start(firstActor, Definition("move.walk", 12, 2, 2));
        var second = runtime.Start(secondActor, Definition("world.open_gate", 20, 0, 5));

        runtime.AdvanceTo(4);

        Assert.Equal(4, runtime.CurrentTick);
        Assert.Equal(ActionExecutionPhase.Active, Assert.Single(runtime.GetActive(firstActor)).Execution.Phase);
        Assert.Equal(ActionExecutionPhase.Startup, Assert.Single(runtime.GetActive(secondActor)).Execution.Phase);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Runtime_does_not_apply_admission_or_fifo_policy()
    {
        var runtime = new ActionExecutionRuntime();
        var actor = EntityId.New();

        var first = runtime.Start(actor, Definition("interaction.open", 10, 0, 1));
        var second = runtime.Start(actor, Definition("interaction.close", 10, 0, 1));

        Assert.Equal(2, runtime.GetActive(actor).Count);
        Assert.Equal(new[] { first, second }, runtime.GetActive(actor).Select(item => item.InstanceId));
    }

    [Fact]
    public void Runtime_snapshot_restores_active_execution_using_external_definition_catalog()
    {
        var runtime = new ActionExecutionRuntime();
        var actor = EntityId.New();
        var definition = Definition("profession.smith", 30, 4, 3);
        runtime.Start(actor, definition);
        runtime.AdvanceTo(7);

        var snapshot = runtime.CaptureState();
        var restored = ActionExecutionRuntime.RestoreState(
            snapshot,
            id => id.Value == definition.ActionId.Value
                ? definition
                : throw new KeyNotFoundException(id.Value));

        var execution = Assert.Single(restored.GetActive(actor)).Execution;
        Assert.Equal(7, restored.CurrentTick);
        Assert.Equal(7, execution.CurrentTick);
        Assert.Equal(ActionExecutionPhase.Active, execution.Phase);
    }

    [Fact]
    public void Runtime_emits_every_timeline_marker_crossed_by_a_multi_tick_advance()
    {
        var runtime = new ActionExecutionRuntime();
        var actor = EntityId.New();
        var definition = new ActionTimelineDefinition(
            new ActionId("npc.open-door"),
            durationTicks: 12,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events:
            [
                new ActionTimelineEvent("animation.raise-hand", 2),
                new ActionTimelineEvent("interaction.door-contact", 4),
                new ActionTimelineEvent("animation.lower-hand", 7)
            ]);
        var instanceId = runtime.Start(actor, definition);

        var emitted = runtime.AdvanceTo(9);

        Assert.Equal(new[] { 2L, 4L, 7L }, emitted.Select(item => item.Tick));
        Assert.All(emitted, item => Assert.Equal(instanceId, item.InstanceId));
        Assert.Equal(
            new[] { "animation.raise-hand", "interaction.door-contact", "animation.lower-hand" },
            emitted.Select(item => item.Event.EventId));
    }

    [Fact]
    public void Runtime_exposes_markers_authored_at_the_action_start_tick()
    {
        var runtime = new ActionExecutionRuntime();
        var actor = EntityId.New();
        runtime.Start(actor, new ActionTimelineDefinition(
            new ActionId("world.activate"),
            durationTicks: 4,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events: [new ActionTimelineEvent("animation.begin", 0)]));

        var marker = Assert.Single(runtime.GetEventsAtCurrentTick());
        Assert.Equal("animation.begin", marker.Event.EventId);
        Assert.Equal(0, marker.Tick);
    }

    [Fact]
    public void Pending_timeline_events_survive_restore_until_the_complete_action_group_is_acknowledged()
    {
        var actor = EntityId.New();
        var definition = new ActionTimelineDefinition(
            new ActionId("action.atomic-events"),
            durationTicks: 10,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events:
            [
                new ActionTimelineEvent("action.first-effect", 2),
                new ActionTimelineEvent("action.second-effect", 4)
            ]);
        var runtime = new ActionExecutionRuntime();
        var instanceId = runtime.Start(actor, definition);

        runtime.AdvanceTo(4);
        var pending = runtime.GetPendingEvents();
        Assert.Equal(2, pending.Count);
        Assert.All(pending, item => Assert.Equal(instanceId, item.InstanceId));
        var batch = Assert.Single(runtime.GetPendingEventBatches());
        Assert.Equal(instanceId, batch.InstanceId);
        Assert.Equal(definition.ActionId.Value, batch.ActionId);
        Assert.Equal(pending.Select(item => item.Sequence), batch.Events.Select(item => item.Sequence));

        var restored = ActionExecutionRuntime.RestoreState(
            runtime.CaptureState(),
            id => id == definition.ActionId ? definition : throw new KeyNotFoundException(id.Value));
        Assert.Equal(pending, restored.GetPendingEvents());

        Assert.Throws<InvalidOperationException>(() =>
            restored.AcknowledgeEvents([pending[0].Sequence]));
        Assert.Equal(2, restored.GetPendingEvents().Count);

        restored.AcknowledgeEvents(pending.Select(item => item.Sequence).ToArray());
        Assert.Empty(restored.GetPendingEvents());
        Assert.Empty(restored.GetEventsAtCurrentTick());
    }

    [Fact]
    public void Runtime_checkpoint_round_trip_preserves_pending_events_and_external_reservations()
    {
        var actor = EntityId.New();
        var reservedActor = EntityId.New();
        var activeDefinition = new ActionTimelineDefinition(
            new ActionId("action.checkpoint-outbox"),
            durationTicks: 8,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events:
            [
                new ActionTimelineEvent("action.started", 0),
                new ActionTimelineEvent("action.progress", 1)
            ]);
        var reservedDefinition = Definition("action.checkpoint-reservation", 8, 0, 1);
        var runtime = new ActionExecutionRuntime();
        runtime.Start(actor, activeDefinition);
        var reservedId = runtime.ReserveInstanceId();
        runtime.AdvanceTo(1);

        var json = JsonSerializer.Serialize(runtime.CaptureState());
        var checkpoint = JsonSerializer.Deserialize<ActionExecutionRuntimeState>(json)!;
        var restored = ActionExecutionRuntime.RestoreState(
            checkpoint,
            id => id == activeDefinition.ActionId ? activeDefinition
                : id == reservedDefinition.ActionId ? reservedDefinition
                : throw new KeyNotFoundException(id.Value));

        Assert.Equal(2, restored.GetPendingEvents().Count);
        Assert.Equal(new[] { reservedId }, restored.CaptureState().ReservedInstanceIds);
        restored.StartWithInstanceId(reservedActor, reservedId, reservedDefinition);
        Assert.Equal(reservedId, Assert.Single(restored.GetActive(reservedActor)).InstanceId);
    }

    [Fact]
    public void Timeline_events_are_sequenced_by_absolute_tick_before_actor_identity()
    {
        var firstActor = new EntityId(Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var secondActor = new EntityId(Guid.Parse("00000000-0000-0000-0000-000000000002"));
        var laterEvent = new ActionTimelineDefinition(
            new ActionId("action.later-event"),
            durationTicks: 8,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events: [new ActionTimelineEvent("action.tick-four", 4)]);
        var earlierEvent = new ActionTimelineDefinition(
            new ActionId("action.earlier-event"),
            durationTicks: 8,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events: [new ActionTimelineEvent("action.tick-three", 2)]);
        var runtime = new ActionExecutionRuntime();
        runtime.Start(firstActor, laterEvent);
        runtime.AdvanceTo(1);
        runtime.Start(secondActor, earlierEvent);

        var emitted = runtime.AdvanceTo(4);

        Assert.Equal(new long[] { 3, 4 }, emitted.Select(item => item.Tick));
        Assert.Equal(
            new[] { secondActor.Value, firstActor.Value },
            emitted.Select(item => item.ActorId));
        Assert.True(emitted[0].Sequence < emitted[1].Sequence);
    }

    [Fact]
    public void Completed_action_keeps_unacknowledged_events_until_consumer_commit()
    {
        var actor = EntityId.New();
        var definition = new ActionTimelineDefinition(
            new ActionId("action.completed-with-pending-event"),
            durationTicks: 2,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events: [new ActionTimelineEvent("action.effect", 1)]);
        var runtime = new ActionExecutionRuntime();
        var instanceId = runtime.Start(actor, definition);

        runtime.AdvanceTo(2);

        Assert.Empty(runtime.GetActive(actor));
        var pending = Assert.Single(runtime.GetPendingEvents());
        Assert.Equal(instanceId, pending.InstanceId);

        var restored = ActionExecutionRuntime.RestoreState(
            runtime.CaptureState(),
            id => id == definition.ActionId ? definition : throw new KeyNotFoundException(id.Value));
        Assert.Single(restored.GetPendingEventBatches());
        restored.AcknowledgeEvents([pending.Sequence]);
        Assert.Empty(restored.GetPendingEvents());
    }

    [Fact]
    public void Failed_action_start_does_not_consume_reserved_id_or_publish_start_markers()
    {
        var actor = EntityId.New();
        var definition = new ActionTimelineDefinition(
            new ActionId("action.start-sequence-overflow"),
            durationTicks: 5,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events: [new ActionTimelineEvent("action.start-marker", 0)]);
        var initial = new ActionExecutionRuntime();
        var reservedId = initial.ReserveInstanceId();
        var snapshot = initial.CaptureState() with { NextEventSequence = long.MaxValue };
        var runtime = ActionExecutionRuntime.RestoreState(
            snapshot,
            id => id == definition.ActionId ? definition : throw new KeyNotFoundException(id.Value));

        Assert.Throws<OverflowException>(() =>
            runtime.StartWithInstanceId(actor, reservedId, definition));

        Assert.Empty(runtime.GetActive(actor));
        Assert.Equal(new[] { reservedId }, runtime.CaptureState().ReservedInstanceIds);
        Assert.Empty(runtime.GetPendingEvents());
        Assert.Equal(long.MaxValue, runtime.CaptureState().NextEventSequence);
    }

    [Fact]
    public void Timeline_advance_does_not_publish_partial_state_when_event_sequence_overflows()
    {
        var actor = EntityId.New();
        var definition = new ActionTimelineDefinition(
            new ActionId("action.sequence-overflow"),
            durationTicks: 5,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events: [new ActionTimelineEvent("action.marker", 1)]);
        var initial = new ActionExecutionRuntime();
        initial.Start(actor, definition);
        var snapshot = initial.CaptureState() with { NextEventSequence = long.MaxValue };
        var runtime = ActionExecutionRuntime.RestoreState(
            snapshot,
            id => id == definition.ActionId ? definition : throw new KeyNotFoundException(id.Value));

        Assert.Throws<OverflowException>(() => runtime.AdvanceTo(1));

        Assert.Equal(0, runtime.CurrentTick);
        Assert.Equal(0, Assert.Single(runtime.GetActive(actor)).Execution.CurrentTick);
        Assert.Empty(runtime.GetPendingEvents());
    }

    [Fact]
    public void External_policy_reservations_can_be_rehydrated_after_runtime_restore()
    {
        var actor = EntityId.New();
        var definition = Definition("action.restored-pending", 8, 0, 1);
        var runtime = new ActionExecutionRuntime();
        var reservedId = runtime.ReserveInstanceId();
        var snapshot = runtime.CaptureState();
        Assert.Contains(reservedId, snapshot.ReservedInstanceIds!);

        var restored = ActionExecutionRuntime.RestoreState(
            snapshot,
            id => id == definition.ActionId ? definition : throw new KeyNotFoundException(id.Value));
        restored.StartWithInstanceId(actor, reservedId, definition);

        Assert.Equal(reservedId, Assert.Single(restored.GetActive(actor)).InstanceId);
    }

    [Fact]
    public void Completed_action_instance_ids_cannot_be_reused()
    {
        var runtime = new ActionExecutionRuntime();
        var actor = EntityId.New();
        var definition = Definition("action.non-reusable-id", 1, 0, 0);
        var instanceId = runtime.Start(actor, definition);
        runtime.AdvanceTo(1);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            runtime.StartWithInstanceId(actor, instanceId, definition));
        Assert.Empty(runtime.GetActive(actor));
    }

    [Fact]
    public void Timeline_events_are_available_at_their_declared_tick()
    {
        var definition = new ActionTimelineDefinition(
            new ActionId("crafting.hammer"),
            durationTicks: 10,
            recoveryTicks: 2,
            activePhaseStartsAtTick: 2,
            events: [new ActionTimelineEvent("hammer.contact", 4)]);

        var execution = ActionExecution.Start(definition, 100).AdvanceTo(104);

        Assert.Equal("hammer.contact", Assert.Single(execution.GetEventsAt(104)).EventId);
        Assert.Empty(execution.GetEventsAt(103));
    }

    [Fact]
    public void Restore_rejects_pending_event_not_authored_by_its_action_definition()
    {
        var actor = EntityId.New();
        var definition = new ActionTimelineDefinition(
            new ActionId("action.restore-event-integrity"),
            durationTicks: 8,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events: [new ActionTimelineEvent("action.real-marker", 2)]);
        var runtime = new ActionExecutionRuntime();
        runtime.Start(actor, definition);
        runtime.AdvanceTo(3);
        var state = runtime.CaptureState();
        var pending = Assert.Single(state.PendingEvents!);
        var tampered = state with
        {
            PendingEvents =
            [
                pending with
                {
                    Event = new ActionTimelineEvent("action.forged-marker", 2)
                }
            ]
        };

        Assert.Throws<InvalidDataException>(() =>
            ActionExecutionRuntime.RestoreState(
                tampered,
                id => id == definition.ActionId ? definition : throw new KeyNotFoundException(id.Value)));
    }

    [Fact]
    public void Restore_rejects_events_with_inconsistent_action_instance_identity()
    {
        var actor = EntityId.New();
        var otherActor = EntityId.New();
        var definition = new ActionTimelineDefinition(
            new ActionId("action.restore-instance-integrity"),
            durationTicks: 8,
            recoveryTicks: 0,
            activePhaseStartsAtTick: 1,
            events:
            [
                new ActionTimelineEvent("action.first", 1),
                new ActionTimelineEvent("action.second", 3)
            ]);
        var runtime = new ActionExecutionRuntime();
        var instanceId = runtime.Start(actor, definition);
        runtime.AdvanceTo(4);
        var state = runtime.CaptureState();
        var events = state.PendingEvents!;
        var tampered = state with
        {
            PendingEvents =
            [
                events[0],
                events[1] with { ActorId = otherActor.Value }
            ]
        };

        Assert.Throws<InvalidDataException>(() =>
            ActionExecutionRuntime.RestoreState(
                tampered,
                id => id == definition.ActionId ? definition : throw new KeyNotFoundException(id.Value)));
        Assert.Equal(instanceId, events[0].InstanceId);
    }

    private static ActionTimelineDefinition Definition(
        string id, int duration, int recovery, int activeStart) =>
        new(new ActionId(id), duration, recovery, activeStart);
}
