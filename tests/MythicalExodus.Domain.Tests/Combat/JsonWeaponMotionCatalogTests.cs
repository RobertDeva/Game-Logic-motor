using MythicalExodus.Infrastructure.Content;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class JsonWeaponMotionCatalogTests
{
    [Fact]
    public void Loader_builds_exact_tick_tracks_for_the_complete_longsword_catalogue()
    {
        var contentRoot = Path.Combine(AppContext.BaseDirectory, "content", "weapon-arts");
        var weaponArt = new JsonWeaponArtCatalog().Load(
            Path.Combine(contentRoot, "longsword.v1.json"));

        var tracks = new JsonWeaponMotionCatalog().Load(
            Path.Combine(contentRoot, "longsword.motion.v1.json"), weaponArt);

        Assert.Equal(32, tracks.Count);
        foreach (var movement in weaponArt.Movements)
        {
            Assert.True(tracks.TryGetValue(movement.Id, out var track));
            Assert.NotNull(track);
            Assert.Equal(movement.DurationTicks + 1, track!.Keyframes.Count);
            Assert.Equal(movement.Id, track.ActionId.ToString());
            Assert.NotNull(track.Keyframes[0].EdgeDirection);
            Assert.NotNull(track.Keyframes[0].PointAxis);
            Assert.True(track.TryGetPose(0, out var first));
            Assert.NotNull(first);
            Assert.True(track.TryGetPose(movement.DurationTicks, out var last));
            Assert.NotNull(last);
            Assert.False(track.TryGetPose(movement.DurationTicks + 1, out _));
        }
    }

    [Fact]
    public void Loader_rejects_an_asset_that_does_not_match_the_catalogue_version()
    {
        var contentRoot = Path.Combine(AppContext.BaseDirectory, "content", "weapon-arts");
        var weaponArt = new JsonWeaponArtCatalog().Load(
            Path.Combine(contentRoot, "longsword.v1.json"));
        var mismatched = new MythicalExodus.Domain.Combat.WeaponArts.WeaponArtDefinition(
            weaponArt.Id, weaponArt.Version + 1, weaponArt.Weapon, weaponArt.ClassIdentity,
            weaponArt.SimulationFrequencyHz, weaponArt.Guards, weaponArt.Movements,
            weaponArt.TransitionRules, weaponArt.Geometry);

        Assert.Throws<InvalidDataException>(() => new JsonWeaponMotionCatalog().Load(
            Path.Combine(contentRoot, "longsword.motion.v1.json"), mismatched));
    }
}
