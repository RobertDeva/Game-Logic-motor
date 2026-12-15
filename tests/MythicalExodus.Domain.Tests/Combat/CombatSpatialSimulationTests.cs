using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatSpatialSimulationTests
{
    [Fact]
    public void Root_motion_is_transformed_by_facing_and_applied_once_per_tick()
    {
        var id = EntityId.New();
        var simulation = new CombatSpatialSimulation();
        simulation.Register(new CombatantSpatialState(
            id,
            new CombatVector3(0m, 0m, 0m),
            new CombatFacing(1m, 0m),
            CombatVector3.Zero));
        var profile = new CombatRootMotionProfile([
            new CombatRootMotionKeyframe(0, CombatVector3.Zero),
            new CombatRootMotionKeyframe(2, new CombatVector3(0m, 0m, 2m))
        ]);
        var definition = new CombatActionTimelineDefinition(
            new MythicalExodus.Domain.Actions.ActionId("test.root-motion"),
            durationTicks: 2,
            recoveryTicks: 0,
            activeWindows: [],
            activePhaseStartsAtTick: 0,
            rootMotion: profile);
        var execution = CombatActionExecution.Start(definition, 0);

        simulation.AdvanceOneTick(1, [
            new CombatScheduledActionSnapshot(1, id, CombatScheduledActionKind.Offensive,
                execution, new CombatActionConcurrencyProfile())
        ]);

        Assert.Equal(new CombatVector3(1m, 0m, 0m), simulation.GetState(id).Position);
        Assert.Equal(new CombatVector3(1m, 0m, 0m), simulation.GetState(id).VelocityPerTick);
        Assert.Equal(new CombatVector3(0m, 0m, 0m), simulation.GetPreviousState(id).Position);

        simulation.AdvanceOneTick(2, [
            new CombatScheduledActionSnapshot(1, id, CombatScheduledActionKind.Offensive,
                execution.AdvanceTo(1), new CombatActionConcurrencyProfile())
        ]);

        Assert.Equal(new CombatVector3(2m, 0m, 0m), simulation.GetState(id).Position);
        Assert.Equal(2, simulation.CurrentTick);
    }

    [Fact]
    public void Root_motion_profile_rejects_non_monotonic_samples()
    {
        Assert.Throws<ArgumentException>(() => new CombatRootMotionProfile([
            new CombatRootMotionKeyframe(0, CombatVector3.Zero),
            new CombatRootMotionKeyframe(2, new CombatVector3(0m, 0m, 1m)),
            new CombatRootMotionKeyframe(1, new CombatVector3(0m, 0m, 2m))
        ]));
    }

    [Fact]
    public void Spatial_simulation_requires_sequential_ticks()
    {
        var simulation = new CombatSpatialSimulation();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            simulation.AdvanceOneTick(2, Array.Empty<CombatScheduledActionSnapshot>()));
    }
    [Fact]
    public void Scheduler_defers_a_second_root_motion_without_retaining_or_auto_starting_it()
    {
        var id = EntityId.New();
        var scheduler = new CombatEncounterActionScheduler();
        scheduler.RegisterCombatant(id, CombatantRole.Player);
        var profile = new CombatRootMotionProfile([
            new CombatRootMotionKeyframe(0, CombatVector3.Zero),
            new CombatRootMotionKeyframe(2, new CombatVector3(0m, 0m, 1m))
        ]);
        var first = scheduler.TryScheduleImmediately(
            id,
            CombatScheduledActionKind.Offensive,
            new CombatActionTimelineDefinition(
                new MythicalExodus.Domain.Actions.ActionId("test.root-first"),
                2, 0, [], activePhaseStartsAtTick: 0, rootMotion: profile),
            new CombatActionConcurrencyProfile(IsDodgeCompatible: true));

        var second = scheduler.TryScheduleImmediately(
            id,
            CombatScheduledActionKind.Dodge,
            new CombatActionTimelineDefinition(
                new MythicalExodus.Domain.Actions.ActionId("test.root-second"),
                2, 0, [], activePhaseStartsAtTick: 0, rootMotion: profile));

        Assert.Equal(CombatActionScheduleStatus.Started, first.Status);
        Assert.Equal(CombatActionScheduleStatus.Deferred, second.Status);
        Assert.Single(scheduler.GetActiveActions(id));
        Assert.Empty(scheduler.CaptureState().PendingActions);

        scheduler.AdvanceTo(2);

        Assert.Empty(scheduler.GetActiveActions(id));
        Assert.Empty(scheduler.CaptureState().PendingActions);
    }

}
