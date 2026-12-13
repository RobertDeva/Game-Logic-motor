using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat.WeaponArts;
using MythicalExodus.Infrastructure.Content;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatWeaponMovementProfileTests
{
    private static readonly string ContentPath = Path.Combine(
        AppContext.BaseDirectory, "content", "weapon-arts", "longsword.v1.json");

    [Fact]
    public void Every_martial_movement_uses_the_same_complete_physical_weapon_geometry()
    {
        var art = new JsonWeaponArtCatalog().Load(ContentPath);
        var geometry = Assert.IsType<WeaponGeometryDefinition>(art.Geometry);
        var profile = CombatWeaponCollisionProfile.FromMovementGeometry(geometry);

        Assert.Equal(new[] { "blade", "point", "guard", "pommel" }, profile.Parts.Select(part => part.Id));
        Assert.Equal(geometry.SubstepsPerTick, profile.SubstepsPerTick);
        Assert.Equal(geometry.SubstepThresholdMeters, profile.SubstepThresholdMeters);
        Assert.All(art.Movements, movement => Assert.False(
            typeof(WeaponArtMovement).GetProperties().Any(property =>
                property.Name.Contains("Collision", StringComparison.OrdinalIgnoreCase))));
    }
}
