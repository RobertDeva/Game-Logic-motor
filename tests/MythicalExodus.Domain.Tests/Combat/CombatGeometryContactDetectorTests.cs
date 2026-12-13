using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Actions;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatGeometryContactDetectorTests
{
    [Fact]
    public void Local_profile_is_transformed_by_position_and_planar_facing()
    {
        var state = new CombatantSpatialState(
            EntityId.New(),
            new CombatVector3(10m, 2m, 20m),
            new CombatFacing(1m, 0m),
            CombatVector3.Zero);
        var profile = new CombatCollisionProfile([
            new CombatLocalSphere(new CombatVector3(0m, 1m, 2m), 0.5m)
        ]);

        var world = Assert.IsType<CombatSphere>(Assert.Single(profile.ToWorldShapes(state)));

        Assert.Equal(new CombatVector3(12m, 3m, 20m), world.Center);
        Assert.Equal(0.5m, world.Radius);
    }

    [Fact]
    public void Detector_returns_stable_candidates_only_for_active_hitbox_intersections()
    {
        var attackerId = EntityId.New();
        var defenderId = EntityId.New();
        var actionDefinition = new CombatActionTimelineDefinition(
            new ActionId("test.geometry.attack"),
            2,
            0,
            [new CombatActionTickWindow(0, 1)],
            activePhaseStartsAtTick: 0);
        var action = new CombatScheduledActionSnapshot(
            17,
            attackerId,
            CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(actionDefinition, 0),
            new CombatActionConcurrencyProfile());
        var attackerState = new CombatantSpatialState(
            attackerId, CombatVector3.Zero, new CombatFacing(1m, 0m), CombatVector3.Zero);
        var defenderState = new CombatantSpatialState(
            defenderId, new CombatVector3(2m, 0m, 0m), CombatFacing.Forward, CombatVector3.Zero);
        var attackProfile = new CombatCollisionProfile([
            new CombatLocalSphere(new CombatVector3(0m, 0m, 2m), 0.5m),
            new CombatLocalSphere(new CombatVector3(0m, 0m, 2m), 0.5m)
        ]);
        var bodyProfile = new CombatCollisionProfile([
            new CombatLocalSphere(CombatVector3.Zero, 0.5m)
        ]);

        var contacts = CombatGeometryContactDetector.FindContacts(
            action, attackProfile, attackerState, bodyProfile, defenderState);

        Assert.Equal(2, contacts.Count);
        Assert.Equal(new CombatGeometryContactCandidate(attackerId, defenderId, 17, 0, 0), contacts[0]);
        Assert.Equal(new CombatGeometryContactCandidate(attackerId, defenderId, 17, 1, 0), contacts[1]);

        var inactiveAction = action with { Execution = action.Execution.AdvanceTo(2) };
        Assert.Empty(CombatGeometryContactDetector.FindContacts(
            inactiveAction, attackProfile, attackerState, bodyProfile, defenderState));
    }

    [Fact]
    public void Empty_profile_safely_disables_contact_generation()
    {
        var attackerId = EntityId.New();
        var defenderId = EntityId.New();
        var definition = new CombatActionTimelineDefinition(
            new ActionId("test.geometry.empty"),
            2, 0, [new CombatActionTickWindow(0, 1)], activePhaseStartsAtTick: 0);
        var action = new CombatScheduledActionSnapshot(
            1, attackerId, CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(definition, 0), new CombatActionConcurrencyProfile());
        var attacker = new CombatantSpatialState(
            attackerId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero);
        var defender = new CombatantSpatialState(
            defenderId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero);

        Assert.Empty(CombatGeometryContactDetector.FindContacts(
            action, new CombatCollisionProfile([]), attacker,
            new CombatCollisionProfile([new CombatLocalSphere(CombatVector3.Zero, 1m)]), defender));
    }

    [Fact]
    public void Detector_rejects_an_action_owned_by_a_different_combatant()
    {
        var attackerId = EntityId.New();
        var wrongId = EntityId.New();
        var defenderId = EntityId.New();
        var definition = new CombatActionTimelineDefinition(
            new ActionId("test.geometry.owner"),
            2, 0, [new CombatActionTickWindow(0, 1)], activePhaseStartsAtTick: 0);
        var action = new CombatScheduledActionSnapshot(
            1, wrongId, CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(definition, 0), new CombatActionConcurrencyProfile());
        var attacker = new CombatantSpatialState(
            attackerId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero);
        var defender = new CombatantSpatialState(
            defenderId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero);

        Assert.Throws<ArgumentException>(() => CombatGeometryContactDetector.FindContacts(
            action, new CombatCollisionProfile([]), attacker,
            new CombatCollisionProfile([]), defender));
    }
}
