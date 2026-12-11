using System.Text.Json;
using MythicalExodus.Application.Characters;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class JsonPlayerCharacterRepositoryTests
{
    [Fact]
    public void SaveAndLoad_PreserveIdentityClassOriginalBaselineCurrentAttributesLevelAndLifecycle()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var initial = new CharacterAttributes(10, 11, 12, 13, 14, 15, 16, 17);
            var current = initial.Increase(CharacterAttribute.Strength, 3);
            var character = PlayerCharacter.Restore(
                EntityId.New(),
                PlayerClass.Warrior,
                initial,
                current,
                isActive: false);
            var repository = new JsonPlayerCharacterRepository(directory);

            repository.Save(character);
            var restored = repository.Load(character.Id);

            Assert.NotNull(restored);
            Assert.Equal(character.Id, restored.Id);
            Assert.Equal(character.Class, restored.Class);
            Assert.Equal(initial, restored.InitialAttributes);
            Assert.Equal(current, restored.Attributes);
            Assert.Equal(character.Level, restored.Level);
            Assert.False(restored.IsActive);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Save_ReplacesTheExistingCharacterRecordAtomically()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var character = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var repository = new JsonPlayerCharacterRepository(directory);
            repository.Save(character);

            Assert.True(character.TryIncreaseAttribute(CharacterAttribute.Vitality).IsSuccess);
            repository.Save(character);

            var restored = new JsonPlayerCharacterRepository(directory).Load(character.Id);
            Assert.NotNull(restored);
            Assert.Equal(character.Attributes, restored.Attributes);
            Assert.Equal(2, restored.Level);
            Assert.Empty(Directory.EnumerateFiles(directory, "*.tmp"));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void LoadAll_ReturnsCharactersInDeterministicIdentityOrder()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var first = new PlayerCharacter(
                new EntityId(Guid.Parse("00000000-0000-0000-0000-000000000002")),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var second = new PlayerCharacter(
                new EntityId(Guid.Parse("00000000-0000-0000-0000-000000000001")),
                PlayerClass.Reaper,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Reaper));
            var repository = new JsonPlayerCharacterRepository(directory);
            repository.Save(first);
            repository.Save(second);

            var all = repository.LoadAll();

            Assert.Equal(new[] { second.Id, first.Id }, all.Select(character => character.Id));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Load_RejectsUnsupportedSchemaVersion()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var id = EntityId.New();
            var path = Path.Combine(directory, $"player-{id.Value:N}.json");
            var document = new
            {
                SchemaVersion = 999,
                EntityId = id.Value,
                PlayerClass = "Warrior",
                IsActive = true,
                InitialAttributes = new { Vitality = 6, Strength = 6, Agility = 4, Endurance = 6, Willpower = 5, Rupture = 5, Dexterity = 4, Harmony = 4 },
                Attributes = new { Vitality = 6, Strength = 6, Agility = 4, Endurance = 6, Willpower = 5, Rupture = 5, Dexterity = 4, Harmony = 4 }
            };
            File.WriteAllText(path, JsonSerializer.Serialize(document));

            Assert.Throws<InvalidDataException>(() => new JsonPlayerCharacterRepository(directory).Load(id));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Load_RejectsCurrentAttributesBelowThePersistedStartingBaseline()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var id = EntityId.New();
            var path = Path.Combine(directory, $"player-{id.Value:N}.json");
            var document = new
            {
                SchemaVersion = 1,
                EntityId = id.Value,
                PlayerClass = "Warrior",
                IsActive = true,
                InitialAttributes = new { Vitality = 6, Strength = 6, Agility = 4, Endurance = 6, Willpower = 5, Rupture = 5, Dexterity = 4, Harmony = 4 },
                Attributes = new { Vitality = 5, Strength = 6, Agility = 4, Endurance = 6, Willpower = 5, Rupture = 5, Dexterity = 4, Harmony = 4 }
            };
            File.WriteAllText(path, JsonSerializer.Serialize(document));

            Assert.Throws<InvalidDataException>(() => new JsonPlayerCharacterRepository(directory).Load(id));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Delete_RemovesOnlyTheRequestedCharacterRecord()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var first = new PlayerCharacter(EntityId.New(), PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var second = new PlayerCharacter(EntityId.New(), PlayerClass.Reaper,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Reaper));
            var repository = new JsonPlayerCharacterRepository(directory);
            repository.Save(first);
            repository.Save(second);

            Assert.True(repository.Delete(first.Id));
            Assert.False(repository.Delete(first.Id));
            Assert.Null(repository.Load(first.Id));
            Assert.NotNull(repository.Load(second.Id));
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
