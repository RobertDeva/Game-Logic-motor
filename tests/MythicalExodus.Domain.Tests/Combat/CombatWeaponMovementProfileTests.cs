using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat.WeaponArts;
using MythicalExodus.Infrastructure.Content;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatWeaponMovementProfileTests
{
    private static readonly string ContentPath = Path.Combine(
        AppContext.BaseDirectory, "content", "weapon-arts", "longsword.v1.json");

    [Fact]
    public void Movement_collision_profile_selects_only_its_authored_weapon_components()
    {
        var art = new JsonWeaponArtCatalog().Load(ContentPath);
        var geometry = Assert.IsType<WeaponGeometryDefinition>(art.Geometry);

        AssertParts(art, geometry, "longsword.oberhau", "blade");
        AssertParts(art, geometry, "longsword.estocada-directa", "point");
        AssertParts(art, geometry, "longsword.versetzen", "blade", "point", "guard", "pommel");
        AssertParts(art, geometry, "longsword.durchwechseln", "blade", "point");
        AssertParts(art, geometry, "longsword.handedrucken", "blade", "guard");
        AssertParts(art, geometry, "longsword.golpe-pomo", "pommel");
        AssertParts(art, geometry, "longsword.control-arma-brazo", "blade", "point", "guard", "pommel");
        AssertParts(art, geometry, "longsword.linea-dominante", "blade", "point", "guard", "pommel");
        AssertParts(art, geometry, "longsword.corte-de-la-apertura", "blade", "point");
    }

    [Fact]
    public void Body_control_profile_cannot_be_misused_as_weapon_geometry()
    {
        var art = new JsonWeaponArtCatalog().Load(ContentPath);
        var geometry = Assert.IsType<WeaponGeometryDefinition>(art.Geometry);
        var movement = art.GetRequiredMovement("longsword.durchlaufen");

        Assert.Equal("body-control", movement.CollisionProfile);
        Assert.Throws<NotSupportedException>(() =>
            CombatWeaponCollisionProfile.ForMovement(geometry, movement));
    }

    private static void AssertParts(
        WeaponArtDefinition art,
        WeaponGeometryDefinition geometry,
        string movementId,
        params string[] expected)
    {
        var movement = art.GetRequiredMovement(movementId);
        var profile = CombatWeaponCollisionProfile.ForMovement(geometry, movement);

        Assert.Equal(expected, profile.Parts.Select(part => part.Id));
        Assert.Equal(geometry.SubstepsPerTick, profile.SubstepsPerTick);
        Assert.Equal(geometry.SubstepThresholdMeters, profile.SubstepThresholdMeters);
    }
}
