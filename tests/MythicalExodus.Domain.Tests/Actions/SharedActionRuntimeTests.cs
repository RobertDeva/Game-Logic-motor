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

    private static ActionTimelineDefinition Definition(
        string id, int duration, int recovery, int activeStart) =>
        new(new ActionId(id), duration, recovery, activeStart);
}
