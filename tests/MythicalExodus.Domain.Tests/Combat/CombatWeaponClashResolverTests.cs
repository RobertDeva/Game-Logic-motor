using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatWeaponClashResolverTests
{
    [Theory]
    [InlineData(0.4999, CombatWeaponClashSeverity.Grazing)]
    [InlineData(0.5, CombatWeaponClashSeverity.Controlled)]
    [InlineData(1.9999, CombatWeaponClashSeverity.Controlled)]
    [InlineData(2.0, CombatWeaponClashSeverity.Forceful)]
    public void Severity_uses_exact_documented_boundaries(
        decimal speed, CombatWeaponClashSeverity expected)
    {
        Assert.Equal(expected, CombatWeaponClashResolver.ClassifySeverity(speed));
    }

    [Theory]
    [InlineData(CombatBladeContactZone.Strong, CombatBladeContactZone.Middle, CombatWeaponClashAdvantagedSide.First)]
    [InlineData(CombatBladeContactZone.Strong, CombatBladeContactZone.Weak, CombatWeaponClashAdvantagedSide.First)]
    [InlineData(CombatBladeContactZone.Middle, CombatBladeContactZone.Strong, CombatWeaponClashAdvantagedSide.Second)]
    [InlineData(CombatBladeContactZone.Middle, CombatBladeContactZone.Weak, CombatWeaponClashAdvantagedSide.First)]
    [InlineData(CombatBladeContactZone.Weak, CombatBladeContactZone.Strong, CombatWeaponClashAdvantagedSide.Second)]
    [InlineData(CombatBladeContactZone.Weak, CombatBladeContactZone.Middle, CombatWeaponClashAdvantagedSide.Second)]
    [InlineData(CombatBladeContactZone.Strong, CombatBladeContactZone.Strong, CombatWeaponClashAdvantagedSide.Balanced)]
    [InlineData(CombatBladeContactZone.Middle, CombatBladeContactZone.Middle, CombatWeaponClashAdvantagedSide.Balanced)]
    [InlineData(CombatBladeContactZone.Weak, CombatBladeContactZone.Weak, CombatWeaponClashAdvantagedSide.Balanced)]
    public void Blade_leverage_is_resolved_for_all_nine_zone_pairs(
        CombatBladeContactZone first, CombatBladeContactZone second,
        CombatWeaponClashAdvantagedSide expected)
    {
        var result = CombatWeaponClashResolver.Resolve([Contact(first, second, 1m)]).Single();
        Assert.Equal(expected, result.Advantage);
    }

    [Fact]
    public void Bind_requires_equal_blade_leverage_non_grazing_contact_and_both_authored_permissions()
    {
        var contact = Contact(CombatBladeContactZone.Middle, CombatBladeContactZone.Middle, 1m);
        Assert.False(CombatWeaponClashResolver.Resolve([contact]).Single().MayEnterBind);
        Assert.True(CombatWeaponClashResolver.Resolve([contact], bothActionsAllowBindContinuation: true).Single().MayEnterBind);
        Assert.False(CombatWeaponClashResolver.Resolve(
            [Contact(CombatBladeContactZone.Middle, CombatBladeContactZone.Middle, 0.49m)],
            bothActionsAllowBindContinuation: true).Single().MayEnterBind);
    }

    [Fact]
    public void Component_contacts_never_gain_blade_advantage_or_bind()
    {
        var contact = Contact(CombatBladeContactZone.Strong, null, 3m);
        var result = CombatWeaponClashResolver.Resolve([contact], bothActionsAllowBindContinuation: true).Single();
        Assert.Equal(CombatWeaponClashOutcomeKind.ComponentContact, result.Outcome);
        Assert.Equal(CombatWeaponClashAdvantagedSide.None, result.Advantage);
        Assert.False(result.MayEnterBind);
    }

    private static CombatWeaponClashContact Contact(
        CombatBladeContactZone? first, CombatBladeContactZone? second, decimal speed)
    {
        var manifold = new CombatContactManifold(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 0m), 0m, 0m)
        {
            FirstShapeParameter = 0.5m,
            SecondShapeParameter = 0.5m
        };
        return new CombatWeaponClashContact(
            "blade", second.HasValue ? "blade" : "guard",
            manifold,
            new CombatContactKinematics(CombatVector3.Zero, speed),
            first, second);
    }
}
