using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Actions;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class AdaptiveWeaponSweepSamplingTests
{
    private static readonly CombatWeaponPose IdentityPose = new(
        CombatVector3.Zero,
        new CombatVector3(1m, 0m, 0m),
        new CombatVector3(0m, 1m, 0m),
        new CombatVector3(0m, 0m, 1m));

    [Fact]
    public void Weapon_to_body_sweep_finds_contact_between_legacy_fixed_samples()
    {
        var attackerId = EntityId.New();
        var defenderId = EntityId.New();
        var action = CreateActiveAttack(attackerId, 71);
        var weapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                CombatVector3.Zero, new CombatVector3(0m, 0m, 1m), 0.02m))
        ], 4, 0.08m);
        var body = new CombatCollisionProfile([
            new CombatLocalSphere(CombatVector3.Zero, 0.02m)
        ]);
        var previousAttacker = State(attackerId, new CombatVector3(-1m, 0m, 0m));
        var currentAttacker = State(attackerId, new CombatVector3(1m, 0m, 0m));
        var defender = State(defenderId, new CombatVector3(0.375m, 0m, 0.5m));

        Assert.Empty(CombatWeaponGeometryContactDetector.FindContacts(
            action, weapon, IdentityPose, previousAttacker, body, defender));
        Assert.Empty(CombatWeaponGeometryContactDetector.FindContacts(
            action, weapon, IdentityPose, currentAttacker, body, defender));

        var contact = Assert.Single(CombatWeaponGeometryContactDetector.FindSweptContacts(
            action, weapon, IdentityPose, IdentityPose,
            previousAttacker, currentAttacker, body, defender, defender));

        Assert.Equal("blade", contact.WeaponPartId);
        Assert.Equal(attackerId, contact.AttackerId);
        Assert.Equal(defenderId, contact.DefenderId);
        Assert.Equal(71, contact.ActionInstanceId);
    }

    [Fact]
    public void Weapon_to_body_sweep_samples_fast_defender_motion_against_stationary_weapon()
    {
        var attackerId = EntityId.New();
        var defenderId = EntityId.New();
        var action = CreateActiveAttack(attackerId, 72);
        var weapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                CombatVector3.Zero, new CombatVector3(0m, 0m, 1m), 0.02m))
        ], 4, 0.08m);
        var body = new CombatCollisionProfile([
            new CombatLocalSphere(CombatVector3.Zero, 0.02m)
        ]);
        var attacker = State(attackerId, CombatVector3.Zero);
        var previousDefender = State(defenderId, new CombatVector3(-1m, 0m, 0.5m));
        var currentDefender = State(defenderId, new CombatVector3(1m, 0m, 0.5m));

        Assert.Empty(CombatWeaponGeometryContactDetector.FindContacts(
            action, weapon, IdentityPose, attacker, body, previousDefender));
        Assert.Empty(CombatWeaponGeometryContactDetector.FindContacts(
            action, weapon, IdentityPose, attacker, body, currentDefender));

        var contact = Assert.Single(CombatWeaponGeometryContactDetector.FindSweptContacts(
            action, weapon, IdentityPose, IdentityPose,
            attacker, attacker, body, previousDefender, currentDefender));

        Assert.Equal("blade", contact.WeaponPartId);
        Assert.Equal(attackerId, contact.AttackerId);
        Assert.Equal(defenderId, contact.DefenderId);
        Assert.Equal(72, contact.ActionInstanceId);
    }

    [Fact]
    public void Named_body_sweep_samples_fast_defender_motion_against_stationary_weapon()
    {
        var attackerId = EntityId.New();
        var defenderId = EntityId.New();
        var action = CreateActiveAttack(attackerId, 73);
        var weapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                CombatVector3.Zero, new CombatVector3(0m, 0m, 1m), 0.02m))
        ], 4, 0.08m);
        var body = new CombatBodyCollisionMap([
            new CombatBodyCollisionZone("torso", new CombatLocalSphere(CombatVector3.Zero, 0.02m))
        ]);
        var attacker = State(attackerId, CombatVector3.Zero);
        var previousDefender = State(defenderId, new CombatVector3(-1m, 0m, 0.5m));
        var currentDefender = State(defenderId, new CombatVector3(1m, 0m, 0.5m));

        Assert.Empty(CombatNamedBodyContactDetector.FindContacts(
            action, weapon, IdentityPose, attacker, body, previousDefender));
        Assert.Empty(CombatNamedBodyContactDetector.FindContacts(
            action, weapon, IdentityPose, attacker, body, currentDefender));

        var contact = Assert.Single(CombatNamedBodyContactDetector.FindSweptContacts(
            action, weapon, IdentityPose, IdentityPose,
            attacker, attacker, body, previousDefender, currentDefender));

        Assert.Equal("blade", contact.WeaponPartId);
        Assert.Equal("torso", contact.DefenderZoneId);
        Assert.Equal(attackerId, contact.AttackerId);
        Assert.Equal(defenderId, contact.DefenderId);
        Assert.Equal(73, contact.ActionInstanceId);
    }

    [Fact]
    public void Weapon_clash_sweep_finds_contact_between_legacy_fixed_samples()
    {
        var firstId = EntityId.New();
        var secondId = EntityId.New();
        var firstWeapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                CombatVector3.Zero, new CombatVector3(0m, 0m, 1m), 0.02m))
        ], 4, 0.08m);
        var secondWeapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                new CombatVector3(-0.5m, 0m, 0m),
                new CombatVector3(0.5m, 0m, 0m), 0.02m))
        ], 4, 0.08m);
        var previousFirst = State(firstId, new CombatVector3(-1m, 0m, 0m));
        var currentFirst = State(firstId, new CombatVector3(1m, 0m, 0m));
        var second = State(secondId, new CombatVector3(0.375m, 0m, 0.5m));

        var contact = Assert.Single(CombatWeaponToWeaponContactDetector.FindSweptContacts(
            firstWeapon, IdentityPose, IdentityPose, previousFirst, currentFirst,
            secondWeapon, IdentityPose, IdentityPose, second, second));

        Assert.Equal("blade", contact.FirstWeaponPartId);
        Assert.Equal("blade", contact.SecondWeaponPartId);
        Assert.NotNull(contact.FirstBladeZone);
        Assert.NotNull(contact.SecondBladeZone);
        Assert.InRange(contact.TimeFraction, 0.42m, 0.46m);
    }

    [Fact]
    public void Sweep_fails_explicitly_when_required_subdivision_exceeds_safety_limit()
    {
        var firstId = EntityId.New();
        var secondId = EntityId.New();
        var firstWeapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                CombatVector3.Zero, new CombatVector3(0m, 0m, 1m), 0.02m))
        ], 4, 0.08m);
        var secondWeapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                new CombatVector3(-0.5m, 0m, 0m),
                new CombatVector3(0.5m, 0m, 0m), 0.02m))
        ], 4, 0.08m);
        var previousFirst = State(firstId, CombatVector3.Zero);
        var currentFirst = State(firstId, new CombatVector3(30m, 0m, 0m));
        var second = State(secondId, new CombatVector3(15m, 0m, 0.5m));

        Assert.Throws<InvalidOperationException>(() =>
            CombatWeaponToWeaponContactDetector.FindSweptContacts(
                firstWeapon, IdentityPose, IdentityPose, previousFirst, currentFirst,
                secondWeapon, IdentityPose, IdentityPose, second, second));
    }

    private static CombatScheduledActionSnapshot CreateActiveAttack(EntityId attackerId, long instanceId)
    {
        var definition = new CombatActionTimelineDefinition(
            new ActionId("test.adaptive-sweep.attack"),
            3,
            0,
            [new CombatActionTickWindow(0, 2)],
            activePhaseStartsAtTick: 0);
        return new CombatScheduledActionSnapshot(
            instanceId,
            attackerId,
            CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(definition, 0).AdvanceTo(1),
            new CombatActionConcurrencyProfile());
    }

    private static CombatantSpatialState State(EntityId id, CombatVector3 position) =>
        new(id, position, CombatFacing.Forward, CombatVector3.Zero);
}
