using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatContactPointVelocityTests
{
    [Fact]
    public void Swept_contact_derives_relative_point_velocity_from_actor_translation()
    {
        var attacker = EntityId.New();
        var defender = EntityId.New();
        var action = CreateAction(attacker);
        var weapon = WeaponAt(new CombatVector3(0m, 0m, 0.5m));
        var pose = IdentityPose();
        var body = BodyAt(CombatVector3.Zero);
        var previousAttacker = State(attacker, CombatVector3.Zero);
        var currentAttacker = State(attacker, new CombatVector3(0m, 0m, 0.1m));
        var defenderState = State(defender, new CombatVector3(0m, 0m, 0.8m));

        var contact = Assert.Single(CombatNamedBodyContactDetector.FindSweptContacts(
            action, weapon, pose, pose,
            previousAttacker, currentAttacker,
            body, defenderState, defenderState, 60m));

        Assert.NotNull(contact.Kinematics);
        Assert.Equal(new CombatVector3(0m, 0m, -6m), contact.Kinematics.RelativeVelocity);
        Assert.Equal(6m, contact.Kinematics.ClosingSpeedMetersPerSecond);
        Assert.Equal(1m, contact.TimeFraction);
    }

    [Fact]
    public void Swept_contact_derives_point_velocity_from_weapon_rotation()
    {
        var attacker = EntityId.New();
        var defender = EntityId.New();
        var action = CreateAction(attacker);
        var weapon = WeaponAt(new CombatVector3(0m, 0m, 0.5m));
        var previousPose = IdentityPose();
        var rotatedPose = new CombatWeaponPose(
            CombatVector3.Zero,
            new CombatVector3(0m, 0m, -1m),
            new CombatVector3(0m, 1m, 0m),
            new CombatVector3(1m, 0m, 0m));
        var body = BodyAt(CombatVector3.Zero);
        var attackerState = State(attacker, CombatVector3.Zero);
        var defenderState = State(defender, new CombatVector3(0.7m, 0m, 0m));

        var contact = Assert.Single(CombatNamedBodyContactDetector.FindSweptContacts(
            action, weapon, previousPose, rotatedPose,
            attackerState, attackerState,
            body, defenderState, defenderState, 60m));

        Assert.NotNull(contact.Kinematics);
        Assert.Equal(new CombatVector3(-30m, 0m, 30m), contact.Kinematics.RelativeVelocity);
        Assert.Equal(30m, contact.Kinematics.ClosingSpeedMetersPerSecond);
        Assert.Equal(1m, contact.TimeFraction);
    }

    private static CombatScheduledActionSnapshot CreateAction(EntityId attacker)
    {
        var timeline = new CombatActionTimelineDefinition(
            new ActionId("test.contact-point-velocity"), 3, 0,
            [new CombatActionTickWindow(0, 2)], activePhaseStartsAtTick: 0);
        return new CombatScheduledActionSnapshot(
            91, attacker, CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(timeline, 0).AdvanceTo(1),
            new CombatActionConcurrencyProfile());
    }

    private static CombatWeaponCollisionProfile WeaponAt(CombatVector3 center) =>
        new([
            new CombatWeaponCollisionPart("blade", new CombatLocalSphere(center, 0.1m))
        ], 4, 0.08m);

    private static CombatBodyCollisionMap BodyAt(CombatVector3 center) =>
        new([new CombatBodyCollisionZone("torso", new CombatLocalSphere(center, 0.1m))]);

    private static CombatWeaponPose IdentityPose() =>
        new(CombatVector3.Zero,
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m),
            new CombatVector3(0m, 0m, 1m));

    private static CombatantSpatialState State(EntityId id, CombatVector3 position) =>
        new(id, position, CombatFacing.Forward, CombatVector3.Zero);
}
