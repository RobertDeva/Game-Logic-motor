using MythicalExodus.Infrastructure.Content;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class JsonWeaponArtCatalogTests
{
    [Fact]
    public void Loads_the_complete_longsword_v3_baseline()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "content", "weapon-arts", "longsword.v1.json");
        var art = new JsonWeaponArtCatalog().Load(path);

        Assert.Equal("weapon-art.longsword.magic-swordsman", art.Id.Value);
        Assert.Equal(3, art.Version);
        Assert.Equal(60, art.SimulationFrequencyHz);
        Assert.NotNull(art.Geometry);
        Assert.Equal(0.95m, art.Geometry.BladeLength);
        Assert.Equal(0.018m, art.Geometry.BladeSweepRadius);
        Assert.Equal(6, art.Guards.Count);
        Assert.Equal(32, art.Movements.Count);
        Assert.Equal(49, art.GetRequiredMovement("longsword.unterhau").DurationTicks);
        Assert.Equal(16m, art.GetRequiredMovement("longsword.unterhau").VitalityDamage);
        Assert.Equal(22m, art.GetRequiredMovement("longsword.unterhau").PosturePressure);
    }

    [Fact]
    public void Preserves_two_distinct_active_windows_for_the_two_hit_special()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "content", "weapon-arts", "longsword.v1.json");
        var art = new JsonWeaponArtCatalog().Load(path);
        var movement = art.GetRequiredMovement("longsword.cruz-del-horizonte");

        Assert.Equal(2, movement.ActiveWindows.Count);
        Assert.Equal(0.30m, movement.ActiveWindows[0].Start);
        Assert.Equal(0.84m, movement.ActiveWindows[1].End);
        Assert.Equal(12m, movement.VitalityDamage);
        Assert.Equal(22m, movement.PosturePressure);
    }

    [Fact]
    public void Movement_lookup_is_stable_and_unknown_ids_are_not_silently_substituted()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "content", "weapon-arts", "longsword.v1.json");
        var art = new JsonWeaponArtCatalog().Load(path);

        Assert.NotNull(art.FindMovement("longsword.zornhau"));
        Assert.Null(art.FindMovement("longsword.not-a-real-move"));
    }
}
