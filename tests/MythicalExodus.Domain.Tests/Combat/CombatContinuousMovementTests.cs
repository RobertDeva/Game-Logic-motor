using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatContinuousMovementTests
{
    [Fact]
    public void Diagonal_input_is_normalized_to_the_same_total_speed_as_cardinal_input()
    {
        var id = EntityId.New();
        var simulation = new CombatSpatialSimulation();
        simulation.Register(new CombatantSpatialState(
            id, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));

        simulation.SetContinuousMovementInput(id, 1m, 1m, 1m);
        simulation.AdvanceOneTick(1, []);

        var displacement = simulation.GetState(id).Position;
        var squaredDistance = (displacement.X * displacement.X) + (displacement.Z * displacement.Z);

        Assert.InRange(Math.Abs(squaredDistance - 1m), 0m, 0.0000000000000000000000001m);
    }

    [Fact]
    public void Continuous_input_is_relative_to_facing_and_moves_at_the_supplied_speed()
    {
        var id = EntityId.New();
        var simulation = new CombatSpatialSimulation();
        simulation.Register(new CombatantSpatialState(
            id, CombatVector3.Zero, new CombatFacing(1m, 0m), CombatVector3.Zero));

        simulation.SetContinuousMovementInput(id, 0m, 1m, 0.25m);
        simulation.AdvanceOneTick(1, []);

        Assert.Equal(new CombatVector3(0.25m, 0m, 0m), simulation.GetState(id).Position);
        Assert.Equal(new CombatVector3(0.25m, 0m, 0m), simulation.GetState(id).VelocityPerTick);
    }

    [Fact]
    public void Zero_direction_stops_continuous_movement_on_the_next_tick()
    {
        var id = EntityId.New();
        var simulation = new CombatSpatialSimulation();
        simulation.Register(new CombatantSpatialState(
            id, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
        simulation.SetContinuousMovementInput(id, 0m, 1m, 1m);
        simulation.AdvanceOneTick(1, []);

        simulation.SetContinuousMovementInput(id, 0m, 0m, 1m);
        simulation.AdvanceOneTick(2, []);

        Assert.Equal(new CombatVector3(0m, 0m, 1m), simulation.GetState(id).Position);
        Assert.Equal(CombatVector3.Zero, simulation.GetState(id).VelocityPerTick);
    }

    [Fact]
    public void Root_motion_takes_precedence_over_continuous_movement_input()
    {
        var id = EntityId.New();
        var simulation = new CombatSpatialSimulation();
        simulation.Register(new CombatantSpatialState(
            id, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
        simulation.SetContinuousMovementInput(id, 1m, 0m, 5m);
        var profile = new CombatRootMotionProfile([
            new CombatRootMotionKeyframe(0, CombatVector3.Zero),
            new CombatRootMotionKeyframe(1, new CombatVector3(0m, 0m, 0.5m))
        ]);
        var definition = new CombatActionTimelineDefinition(
            new MythicalExodus.Domain.Actions.ActionId("test.continuous-root-motion"),
            durationTicks: 1,
            recoveryTicks: 0,
            activeWindows: [],
            activePhaseStartsAtTick: 0,
            rootMotion: profile);
        var execution = CombatActionExecution.Start(definition, 0);

        simulation.AdvanceOneTick(1, [
            new CombatScheduledActionSnapshot(1, id, CombatScheduledActionKind.Offensive,
                execution, new CombatActionConcurrencyProfile())
        ]);

        Assert.Equal(new CombatVector3(0m, 0m, 0.5m), simulation.GetState(id).Position);
    }

    [Fact]
    public void Negative_speed_is_rejected()
    {
        var id = EntityId.New();
        var simulation = new CombatSpatialSimulation();
        simulation.Register(new CombatantSpatialState(
            id, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            simulation.SetContinuousMovementInput(id, 0m, 1m, -1m));
    }
}
