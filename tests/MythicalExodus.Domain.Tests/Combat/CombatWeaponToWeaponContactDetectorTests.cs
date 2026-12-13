using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatWeaponToWeaponContactDetectorTests
{
    [Theory]
    [InlineData(0.0, CombatBladeContactZone.Strong)]
    [InlineData(0.349999, CombatBladeContactZone.Strong)]
    [InlineData(0.35, CombatBladeContactZone.Middle)]
    [InlineData(0.699999, CombatBladeContactZone.Middle)]
    [InlineData(0.70, CombatBladeContactZone.Weak)]
    [InlineData(1.0, CombatBladeContactZone.Weak)]
    public void Blade_contact_zone_uses_normative_guard_to_tip_boundaries(
        decimal parameter, CombatBladeContactZone expected)
    {
        Assert.Equal(expected, CombatWeaponToWeaponContactDetector.ClassifyBladeContact(parameter));
    }

    [Fact]
    public void Swept_detector_finds_real_blade_to_blade_contact_and_both_contact_zones()
    {
        var firstId = EntityId.New();
        var secondId = EntityId.New();
        var firstProfile = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                CombatVector3.Zero, new CombatVector3(0m, 0m, 1m), 0.1m))
        ], 4, 0.08m);
        var secondProfile = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                new CombatVector3(-0.5m, 0m, 0m), new CombatVector3(0.5m, 0m, 0m), 0.1m))
        ], 4, 0.08m);
        var pose = new CombatWeaponPose(
            CombatVector3.Zero,
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m),
            new CombatVector3(0m, 0m, 1m));
        var firstState = State(firstId, CombatVector3.Zero);
        var secondState = State(secondId, new CombatVector3(0m, 0m, 0.5m));

        var contact = Assert.Single(CombatWeaponToWeaponContactDetector.FindSweptContacts(
            firstProfile, pose, pose, firstState, firstState,
            secondProfile, pose, pose, secondState, secondState));

        Assert.Equal("blade", contact.FirstWeaponPartId);
        Assert.Equal("blade", contact.SecondWeaponPartId);
        Assert.Equal(CombatBladeContactZone.Middle, contact.FirstBladeZone);
        Assert.Equal(CombatBladeContactZone.Middle, contact.SecondBladeZone);
        Assert.Equal(0.2m, contact.Manifold.PenetrationDepth);
        Assert.Equal(0m, contact.TimeFraction);
    }

    [Fact]
    public void Blade_contact_zone_rejects_parameters_outside_segment()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CombatWeaponToWeaponContactDetector.ClassifyBladeContact(-0.001m));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CombatWeaponToWeaponContactDetector.ClassifyBladeContact(1.001m));
    }

    private static CombatantSpatialState State(EntityId id, CombatVector3 position) =>
        new(id, position, CombatFacing.Forward, CombatVector3.Zero);
}
