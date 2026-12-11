using System.Text.Json;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Domain.Tests.Resources;

public sealed class JsonPlayerEnergyStateRepositoryTests
{
    private static PlayerEnergyState CreateState(EntityId playerId)
    {
        var attributes = PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior);
        var statistics = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(attributes)).Resources;
        return PlayerEnergyState.Create(playerId, statistics)
            .TryUnlock(PlayerEnergyType.NaturalEnergy, 7m).Value
            .TrySpend(PlayerEnergyType.Aura, 3m).Value;
    }

    [Fact]
    public void EnergyStates_RoundTripWithAllPoolsUnlocksAndRevision()
    {
        var path = CreatePath();
        try
        {
            var repository = new JsonCombatTemporalStateStore(path);
            var playerId = EntityId.New();
            var state = CreateState(playerId);
            repository.SaveEnergyState(state);

            var restored = new JsonCombatTemporalStateStore(path).LoadEnergyState(playerId);
            Assert.Equal(state, restored);
            Assert.Equal(state.Revision, restored!.Revision);
            Assert.True(restored.NaturalEnergyUnlocked);
            Assert.Equal(7m, restored.NaturalEnergy.Current);
            Assert.Equal(state.Aura, restored.Aura);
        }
        finally { DeletePath(path); }
    }

    [Fact]
    public void SaveEnergyState_CreatesOnlyAndCannotOverwriteAnExistingAuthoritativeState()
    {
        var path = CreatePath();
        try
        {
            var repository = new JsonCombatTemporalStateStore(path);
            var playerId = EntityId.New();
            var initial = CreateState(playerId);
            repository.SaveEnergyState(initial);

            var replacement = initial.TrySpend(PlayerEnergyType.Aura, 1m).Value;
            Assert.Throws<InvalidOperationException>(() => repository.SaveEnergyState(replacement));
            Assert.Equal(initial, repository.LoadEnergyState(playerId));
        }
        finally { DeletePath(path); }
    }

    [Fact]
    public void DeleteEnergyState_RemovesOnlyTheEnergyState()
    {
        var path = CreatePath();
        try
        {
            var repository = new JsonCombatTemporalStateStore(path);
            var playerId = EntityId.New();
            repository.SaveEnergyState(CreateState(playerId));
            Assert.True(repository.DeleteEnergyState(playerId));
            Assert.Null(repository.LoadEnergyState(playerId));
            Assert.False(repository.DeleteEnergyState(playerId));
        }
        finally { DeletePath(path); }
    }

    [Fact]
    public void SchemaSeven_MigratesToSchemaEightWithEmptyPlayerEnergyCollection()
    {
        var path = CreatePath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(new
            {
                SchemaVersion = 7,
                CurrentTick = 12L,
                TicksPerSecond = 60m,
                Combatants = Array.Empty<object>(),
                CommittedImpactIds = Array.Empty<Guid>(),
                PendingImpactOutbox = Array.Empty<object>(),
                PlayerCharacters = Array.Empty<object>(),
                SoulWallets = Array.Empty<object>()
            }));
            var repository = new JsonCombatTemporalStateStore(path);
            Assert.Empty(repository.LoadAllEnergyStates());
            repository.SaveEnergyState(CreateState(EntityId.New()));
            using var migrated = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(8, migrated.RootElement.GetProperty("SchemaVersion").GetInt32());
            Assert.Equal(1, migrated.RootElement.GetProperty("PlayerEnergyStates").GetArrayLength());
        }
        finally { DeletePath(path); }
    }

    private static string CreatePath() => Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "save.json");
    private static void DeletePath(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
