using MythicalExodus.Application.Content;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Infrastructure.Content;

namespace MythicalExodus.Domain.Tests.Content;

public sealed class JsonCombatantProfileCatalogTests
{
    [Fact]
    public void Load_ValidatesAndExposesProfilesInDeterministicOrder()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "combatants.json");
            File.WriteAllText(path, """
            {
              "schemaVersion": 1,
              "profiles": [
                {
                  "id": "enemy.wolf",
                  "version": 2,
                  "role": "enemy",
                  "attributes": { "vitality": 10, "strength": 11, "agility": 12, "endurance": 13, "willpower": 14, "rupture": 15, "dexterity": 16, "harmony": 17 },
                  "impactDebtCapacity": 100,
                  "impactDebtDecayTimeSeconds": 2,
                  "vitalityBarMaximums": [120, 150],
                  "maximumPosture": 80,
                  "hasShield": false,
                  "equipmentAbsorptionLog": 0.1,
                  "guardAlignmentLog": 0.2
                },
                {
                  "id": "boss.guardian",
                  "version": 4,
                  "role": "enemy",
                  "attributes": { "vitality": 20, "strength": 21, "agility": 22, "endurance": 23, "willpower": 24, "rupture": 25, "dexterity": 26, "harmony": 27 },
                  "impactDebtCapacity": 200,
                  "impactDebtDecayTimeSeconds": 3,
                  "vitalityBarMaximums": [300, 350, 400],
                  "maximumPosture": 160,
                  "hasShield": true,
                  "equipmentAbsorptionLog": 0.3,
                  "guardAlignmentLog": 0.4
                }
              ]
            }
            """);

            var catalog = new JsonCombatantProfileCatalog(path);
            var profile = catalog.GetRequired(new ContentId("boss.guardian"));
            var definition = profile.CreateDefinition(EntityId.New());

            Assert.Equal(new[] { "boss.guardian", "enemy.wolf" }, catalog.Profiles.Select(item => item.Id.Value));
            Assert.Equal(4, profile.Version);
            Assert.Equal(CombatantRole.Enemy, definition.Role);
            Assert.Equal(new[] { 300m, 350m, 400m }, definition.VitalityBarMaximums);
            Assert.Equal(160m, definition.MaximumPosture);
            Assert.True(definition.HasShield);
            Assert.Equal(0.3m, definition.EquipmentAbsorptionLog);
            Assert.Equal(0.4m, definition.GuardAlignmentLog);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }


    [Fact]
    public void Load_restores_authored_named_body_collision_zones()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "combatants.json");
            File.WriteAllText(path, """
            {
              "schemaVersion": 1,
              "profiles": [{
                "id": "enemy.guard",
                "version": 1,
                "role": "enemy",
                "attributes": { "vitality": 10, "strength": 10, "agility": 10, "endurance": 10, "willpower": 10, "rupture": 10, "dexterity": 10, "harmony": 10 },
                "impactDebtCapacity": 100,
                "impactDebtDecayTimeSeconds": 2,
                "bodyCollisionZones": [
                  { "id": "torso", "shape": "sphere", "radius": 0.35, "centerX": 0, "centerY": 1.1, "centerZ": 0 },
                  { "id": "left-forearm", "shape": "capsule", "radius": 0.08, "startX": -0.3, "startY": 0.8, "startZ": 0, "endX": -0.5, "endY": 0.5, "endZ": 0 }
                ]
              }]
            }
            """);

            var definition = new JsonCombatantProfileCatalog(path)
                .GetRequired(new ContentId("enemy.guard"))
                .CreateDefinition(EntityId.New());

            var zones = Assert.IsType<CombatBodyCollisionMap>(definition.BodyCollisionMap);
            Assert.Equal(new[] { "torso", "left-forearm" }, zones.Zones.Select(zone => zone.Id));
            Assert.IsType<CombatLocalSphere>(zones.Zones[0].Shape);
            Assert.IsType<CombatLocalCapsule>(zones.Zones[1].Shape);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Load_rejects_incomplete_authored_body_zone_geometry()
    {
        AssertInvalidDocument("""
        {
          "schemaVersion": 1,
          "profiles": [{
            "id": "enemy.invalid-zone",
            "version": 1,
            "role": "enemy",
            "attributes": { "vitality": 1, "strength": 1, "agility": 1, "endurance": 1, "willpower": 1, "rupture": 1, "dexterity": 1, "harmony": 1 },
            "impactDebtCapacity": 1,
            "impactDebtDecayTimeSeconds": 1,
            "bodyCollisionZones": [{ "id": "torso", "shape": "sphere", "radius": 0.2 }]
          }]
        }
        """);
    }

    [Fact]
    public void Load_RejectsUnsupportedContentSchema()
    {
        AssertInvalidDocument("""
        { "schemaVersion": 99, "profiles": [] }
        """);
    }

    [Fact]
    public void Load_RejectsDuplicateProfileIdentifiers()
    {
        AssertInvalidDocument("""
        {
          "schemaVersion": 1,
          "profiles": [
            { "id": "enemy.wolf", "version": 1, "role": "enemy", "attributes": { "vitality": 1, "strength": 1, "agility": 1, "endurance": 1, "willpower": 1, "rupture": 1, "dexterity": 1, "harmony": 1 }, "impactDebtCapacity": 1, "impactDebtDecayTimeSeconds": 1 },
            { "id": "enemy.wolf", "version": 2, "role": "enemy", "attributes": { "vitality": 1, "strength": 1, "agility": 1, "endurance": 1, "willpower": 1, "rupture": 1, "dexterity": 1, "harmony": 1 }, "impactDebtCapacity": 1, "impactDebtDecayTimeSeconds": 1 }
          ]
        }
        """);
    }

    [Fact]
    public void Load_RejectsInvalidAttributesAndProfileValues()
    {
        AssertInvalidDocument("""
        {
          "schemaVersion": 1,
          "profiles": [
            { "id": "enemy.invalid", "version": 1, "role": "enemy", "attributes": { "vitality": 100, "strength": 1, "agility": 1, "endurance": 1, "willpower": 1, "rupture": 1, "dexterity": 1, "harmony": 1 }, "impactDebtCapacity": 1, "impactDebtDecayTimeSeconds": 1 }
          ]
        }
        """);
    }

    [Fact]
    public void Load_RejectsInvalidContentIdentifiers()
    {
        AssertInvalidDocument("""
        {
          "schemaVersion": 1,
          "profiles": [
            { "id": "Enemy.Wolf", "version": 1, "role": "enemy", "attributes": { "vitality": 1, "strength": 1, "agility": 1, "endurance": 1, "willpower": 1, "rupture": 1, "dexterity": 1, "harmony": 1 }, "impactDebtCapacity": 1, "impactDebtDecayTimeSeconds": 1 }
          ]
        }
        """);
    }

    [Fact]
    public void GetRequired_RejectsMissingProfiles()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "empty.json");
            File.WriteAllText(path, """{ "schemaVersion": 1, "profiles": [] }""");
            var catalog = new JsonCombatantProfileCatalog(path);

            Assert.Null(catalog.Find(new ContentId("enemy.missing")));
            Assert.Throws<KeyNotFoundException>(() => catalog.GetRequired(new ContentId("enemy.missing")));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static void AssertInvalidDocument(string json)
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var path = Path.Combine(directory, "invalid.json");
            File.WriteAllText(path, json);
            Assert.Throws<InvalidDataException>(() => new JsonCombatantProfileCatalog(path));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }
}
