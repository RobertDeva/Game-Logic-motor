using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Combat.WeaponArts;
using MythicalExodus.Infrastructure.Content;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatWeaponCollisionProfileTests
{
    private static readonly string ContentPath = Path.Combine(
        AppContext.BaseDirectory, "content", "weapon-arts", "longsword.v1.json");

    [Fact]
    public void Loads_authored_longsword_dimensions_and_builds_named_components()
    {
        var art = new JsonWeaponArtCatalog().Load(ContentPath);
        var geometry = Assert.IsType<WeaponGeometryDefinition>(art.Geometry);
        Assert.Equal("metres", geometry.Units);
        Assert.Equal(1.25m, geometry.TotalLength);
        Assert.Equal(0.95m, geometry.BladeLength);
        Assert.Equal(0.25m, geometry.GripLength);
        Assert.Equal(0.12m, geometry.GuardWidth);
        Assert.Equal(0.018m, geometry.BladeSweepRadius);
        Assert.Equal(0.025m, geometry.PointRadius);
        Assert.Equal(0.025m, geometry.GuardRadius);
        Assert.Equal(0.035m, geometry.PommelRadius);
        Assert.Equal(4, geometry.SubstepsPerTick);
        Assert.Equal(0.08m, geometry.SubstepThresholdMeters);

        var profile = CombatWeaponCollisionProfile.FromGeometry(geometry);
        Assert.Equal(new[] { "blade", "point", "guard", "pommel" }, profile.Parts.Select(p => p.Id));
        var blade = Assert.IsType<CombatLocalCapsule>(profile.Parts[0].Shape);
        Assert.Equal(CombatVector3.Zero, blade.Start);
        Assert.Equal(new CombatVector3(0m, 0m, 0.95m), blade.End);
        Assert.Equal(0.018m, blade.Radius);
        var point = Assert.IsType<CombatLocalSphere>(profile.Parts[1].Shape);
        Assert.Equal(new CombatVector3(0m, 0m, 0.95m), point.Center);
        Assert.Equal(0.025m, point.Radius);
        var guard = Assert.IsType<CombatLocalCapsule>(profile.Parts[2].Shape);
        Assert.Equal(new CombatVector3(-0.06m, 0m, 0m), guard.Start);
        Assert.Equal(new CombatVector3(0.06m, 0m, 0m), guard.End);
        var pommel = Assert.IsType<CombatLocalSphere>(profile.Parts[3].Shape);
        Assert.Equal(new CombatVector3(0m, 0m, -0.25m), pommel.Center);
    }

    [Fact]
    public void Transforms_weapon_local_pose_through_wielder_position_and_facing()
    {
        var art = new JsonWeaponArtCatalog().Load(ContentPath);
        var profile = CombatWeaponCollisionProfile.FromGeometry(Assert.IsType<WeaponGeometryDefinition>(art.Geometry));
        var pose = new CombatWeaponPose(
            new CombatVector3(0m, 0m, 0m),
            new CombatVector3(0m, 0m, -1m),
            new CombatVector3(0m, 1m, 0m),
            new CombatVector3(1m, 0m, 0m));
        var wielder = new CombatantSpatialState(
            EntityId.New(), new CombatVector3(1m, 2m, 3m),
            new CombatFacing(1m, 0m), CombatVector3.Zero);

        var world = profile.ToWorldShapes(pose, wielder);
        var blade = Assert.IsType<CombatCapsule>(world[0]);
        Assert.Equal(new CombatVector3(1m, 2m, 3m), blade.Start);
        Assert.Equal(new CombatVector3(1m, 2m, 2.05m), blade.End);
    }

    [Fact]
    public void Rejects_non_orthonormal_or_left_handed_weapon_pose()
    {
        Assert.Throws<ArgumentException>(() => new CombatWeaponPose(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m), new CombatVector3(0m, 0m, -1m)));
        Assert.Throws<ArgumentException>(() => new CombatWeaponPose(
            CombatVector3.Zero, new CombatVector3(2m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m), new CombatVector3(0m, 0m, 1m)));
    }

    [Fact]
    public void Weapon_contact_requires_active_hitbox_and_actual_intersection()
    {
        var attackerId = EntityId.New();
        var defenderId = EntityId.New();
        var timeline = new CombatActionTimelineDefinition(
            new ActionId("test.longsword.contact"), 3, 0,
            [new CombatActionTickWindow(0, 2)], activePhaseStartsAtTick: 0);
        var action = new CombatScheduledActionSnapshot(
            23, attackerId, CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(timeline, 0), new CombatActionConcurrencyProfile());
        var art = new JsonWeaponArtCatalog().Load(ContentPath);
        var weapon = CombatWeaponCollisionProfile.FromGeometry(Assert.IsType<WeaponGeometryDefinition>(art.Geometry));
        var target = new CombatCollisionProfile([new CombatLocalSphere(CombatVector3.Zero, 0.1m)]);
        var attackerState = new CombatantSpatialState(
            attackerId, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero);
        var targetState = new CombatantSpatialState(
            defenderId, new CombatVector3(0m, 0m, 0.5m), CombatFacing.Forward, CombatVector3.Zero);
        var pose = new CombatWeaponPose(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m), new CombatVector3(0m, 0m, 1m));

        var contact = Assert.Single(CombatWeaponGeometryContactDetector.FindContacts(
            action, weapon, pose, attackerState, target, targetState));
        Assert.Equal("blade", contact.WeaponPartId);
        Assert.Equal(attackerId, contact.AttackerId);
        Assert.Equal(defenderId, contact.DefenderId);

        var inactive = action with { Execution = action.Execution.AdvanceTo(3) };
        Assert.Empty(CombatWeaponGeometryContactDetector.FindContacts(
            inactive, weapon, pose, attackerState, target, targetState));
        Assert.Empty(CombatWeaponGeometryContactDetector.FindContacts(
            action, weapon, pose, attackerState, target,
            targetState.WithMotion(new CombatVector3(0m, 0m, 2m), CombatVector3.Zero)));
    }
    [Fact]
    public void Swept_weapon_contact_detects_a_target_between_tick_endpoints()
    {
        var attackerId = EntityId.New();
        var defenderId = EntityId.New();
        var timeline = new CombatActionTimelineDefinition(
            new ActionId("test.longsword.swept-contact"), 3, 0,
            [new CombatActionTickWindow(0, 2)], activePhaseStartsAtTick: 0);
        var action = new CombatScheduledActionSnapshot(
            41, attackerId, CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(timeline, 0).AdvanceTo(1),
            new CombatActionConcurrencyProfile());
        var art = new JsonWeaponArtCatalog().Load(ContentPath);
        var weapon = CombatWeaponCollisionProfile.FromGeometry(Assert.IsType<WeaponGeometryDefinition>(art.Geometry));
        var target = new CombatCollisionProfile([new CombatLocalSphere(CombatVector3.Zero, 0.1m)]);
        var previousAttacker = new CombatantSpatialState(
            attackerId, new CombatVector3(-1m, 0m, 0m), CombatFacing.Forward, CombatVector3.Zero);
        var currentAttacker = new CombatantSpatialState(
            attackerId, new CombatVector3(1m, 0m, 0m), CombatFacing.Forward, new CombatVector3(2m, 0m, 0m));
        var previousDefender = new CombatantSpatialState(
            defenderId, new CombatVector3(0m, 0m, 0.5m), CombatFacing.Forward, CombatVector3.Zero);
        var currentDefender = previousDefender;
        var pose = new CombatWeaponPose(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m), new CombatVector3(0m, 0m, 1m));

        Assert.Empty(CombatWeaponGeometryContactDetector.FindContacts(
            action, weapon, pose, previousAttacker, target, previousDefender));
        Assert.Empty(CombatWeaponGeometryContactDetector.FindContacts(
            action, weapon, pose, currentAttacker, target, currentDefender));

        var contact = Assert.Single(CombatWeaponGeometryContactDetector.FindSweptContacts(
            action, weapon, pose, pose,
            previousAttacker, currentAttacker,
            target, previousDefender, currentDefender));

        Assert.Equal("blade", contact.WeaponPartId);
        Assert.Equal(attackerId, contact.AttackerId);
        Assert.Equal(defenderId, contact.DefenderId);
        Assert.Equal(41, contact.ActionInstanceId);
    }

}
