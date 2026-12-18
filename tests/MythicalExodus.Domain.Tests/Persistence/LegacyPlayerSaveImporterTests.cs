using System.Security.Cryptography;
using System.Text.Json.Nodes;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class LegacyPlayerSaveImporterTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(7, true)]
    [InlineData(8, true)]
    [InlineData(9, true)]
    public async Task ImportHandlesEverySupportedLegacySchemaWithoutChangingSource(
        int schemaVersion,
        bool containsPlayerCharacters)
    {
        using var directory = new TemporaryDirectory();
        var legacyPath = Path.Combine(directory.Path, $"legacy-v{schemaVersion}.json");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        var player = CreatePlayer();
        using (var legacy = new JsonCombatTemporalStateStore(legacyPath))
        {
            legacy.Save(player);
            legacy.SaveWallet(SoulWallet.Create(player.Id, 375));
            var stats = new DerivedStatisticsContractFactory().Create(
                new DerivedStatisticsCalculator().Calculate(player.Attributes));
            legacy.SaveEnergyState(PlayerEnergyState.Create(player.Id, stats.Resources));
            legacy.Register(CreateCombatant(player.Id, 72m, 18m));
            legacy.SaveAtRest();
        }

        var document = JsonNode.Parse(File.ReadAllText(legacyPath))!.AsObject();
        document["SchemaVersion"] = schemaVersion;
        if (schemaVersion == 1)
        {
            document.Remove("CurrentTick");
            document.Remove("TicksPerSecond");
            foreach (var combatant in document["Combatants"]!.AsArray())
                combatant!.AsObject().Remove("IsActive");
        }
        else if (schemaVersion == 2)
        {
            document.Remove("TicksPerSecond");
        }

        if (schemaVersion <= 4)
        {
            document.Remove("CommittedImpactIds");
            document.Remove("PendingImpactOutbox");
        }
        if (schemaVersion <= 5)
        {
            document.Remove("PlayerCharacters");
            document.Remove("SoulWallets");
            document.Remove("PlayerEnergyStates");
        }
        else if (schemaVersion == 6)
        {
            document.Remove("SoulWallets");
            document.Remove("PlayerEnergyStates");
        }
        else if (schemaVersion == 7)
        {
            document.Remove("PlayerEnergyStates");
        }
        if (schemaVersion <= 8)
            document.Remove("CommittedImpactFingerprints");
        if (schemaVersion <= 8)
            document.Remove("RuntimeCheckpointJson");

        File.WriteAllText(legacyPath, document.ToJsonString());
        var sourceHash = SHA256.HashData(File.ReadAllBytes(legacyPath));

        if (!containsPlayerCharacters)
        {
            var exception = Assert.Throws<InvalidDataException>(() =>
                LegacyPlayerSaveImporter.ImportJsonFile(
                    legacyPath, saveDirectory, "campaign", new AllowSaveAuthority()));
            Assert.Contains("no player characters", exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(Directory.Exists(saveDirectory) &&
                Directory.GetFiles(saveDirectory, "*.sav").Length > 0);
        }
        else
        {
            var result = LegacyPlayerSaveImporter.ImportJsonFile(
                legacyPath, saveDirectory, "campaign", new AllowSaveAuthority());
            var snapshot = await new PlayerSaveSnapshotLoader(new JsonFileSaveTransactionStore(saveDirectory))
                .LoadAsync(new SaveSlotId("campaign"));

            Assert.Equal(1, result.ImportedCharacters);
            Assert.Equal(schemaVersion >= 7 ? 1 : 0, result.ImportedSoulWallets);
            Assert.Equal(schemaVersion >= 8 ? 1 : 0, result.ImportedEnergyStates);
            Assert.Equal(1, result.ImportedCombatSurvivalStates);
            Assert.Equal(player.Id, Assert.Single(snapshot!.Characters).Id);
            Assert.Equal(schemaVersion >= 7 ? 375 : 0, snapshot.SoulWallets.SingleOrDefault()?.Balance ?? 0);
            Assert.Equal(schemaVersion >= 8, snapshot.EnergyStates.Count == 1);
            Assert.Equal(0, Assert.Single(snapshot.CombatSurvivalStates).Revision);
        }

        Assert.Equal(sourceHash, SHA256.HashData(File.ReadAllBytes(legacyPath)));
    }

    [Fact]
    public async Task JsonImportCopiesOnlyPlayerOwnedDomainsAndLeavesLegacyFileUnchanged()
    {
        using var directory = new TemporaryDirectory();
        var legacyPath = Path.Combine(directory.Path, "legacy.json");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        var player = CreatePlayer();
        var enemyId = EntityId.New();

        using (var legacy = new JsonCombatTemporalStateStore(legacyPath))
        {
            legacy.Save(player);
            legacy.SaveWallet(SoulWallet.Create(player.Id, 420));
            var playerStatistics = new DerivedStatisticsContractFactory().Create(
                new DerivedStatisticsCalculator().Calculate(player.Attributes));
            legacy.SaveEnergyState(PlayerEnergyState.Create(player.Id, playerStatistics.Resources));
            legacy.Register(CreateCombatant(player.Id, 80m, 25m));
            legacy.Register(CreateCombatant(enemyId, 30m, 70m));
            legacy.SaveAtRest();
        }

        var sourceHash = SHA256.HashData(File.ReadAllBytes(legacyPath));
        var result = LegacyPlayerSaveImporter.ImportJsonFile(
            legacyPath, saveDirectory, "campaign", new AllowSaveAuthority());

        var snapshot = await new PlayerSaveSnapshotLoader(new JsonFileSaveTransactionStore(saveDirectory))
            .LoadAsync(new SaveSlotId("campaign"));

        Assert.Equal(1, result.ImportedCharacters);
        Assert.Equal(1, result.ImportedSoulWallets);
        Assert.Equal(1, result.ImportedEnergyStates);
        Assert.Equal(1, result.ImportedCombatSurvivalStates);
        Assert.Equal(1, result.TargetRevision);
        Assert.Equal(player.Id, Assert.Single(snapshot!.Characters).Id);
        Assert.Equal(420, Assert.Single(snapshot.SoulWallets).Balance);
        Assert.Equal(player.Id, Assert.Single(snapshot.EnergyStates).PlayerId);
        var survival = Assert.Single(snapshot.CombatSurvivalStates);
        Assert.Equal(player.Id, survival.PlayerId);
        Assert.Equal(0, survival.Revision);
        Assert.Equal(80m, survival.Resources.Vitality.CurrentBar!.Current);
        Assert.Equal(25m, survival.Resources.Posture.Current);
        Assert.DoesNotContain(enemyId, snapshot.CombatSurvivalStates.Select(state => state.PlayerId));
        Assert.Equal(sourceHash, SHA256.HashData(File.ReadAllBytes(legacyPath)));
    }

    [Fact]
    public async Task SqliteImportReadsAnExistingSlotWithoutChangingTheLegacyDatabase()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "legacy.sqlite3");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        var player = CreatePlayer();

        using (var legacy = new SqliteCombatTemporalStateStore(databasePath, "old-campaign"))
        {
            legacy.Save(player);
            legacy.SaveWallet(SoulWallet.Create(player.Id, 900));
            legacy.Register(CreateCombatant(player.Id, 65m, 15m));
            legacy.SaveAtRest();
        }

        var sourceHash = SHA256.HashData(File.ReadAllBytes(databasePath));
        var result = LegacyPlayerSaveImporter.ImportSqliteSlot(
            databasePath, "old-campaign", saveDirectory, "new-campaign", new AllowSaveAuthority());

        var snapshot = await new PlayerSaveSnapshotLoader(new JsonFileSaveTransactionStore(saveDirectory))
            .LoadAsync(new SaveSlotId("new-campaign"));

        Assert.Equal(1, result.ImportedCharacters);
        Assert.Equal(1, result.ImportedSoulWallets);
        Assert.Equal(1, result.ImportedCombatSurvivalStates);
        Assert.Equal(900, Assert.Single(snapshot!.SoulWallets).Balance);
        Assert.Equal(65m, Assert.Single(snapshot.CombatSurvivalStates).Resources.Vitality.CurrentBar!.Current);
        Assert.Equal(sourceHash, SHA256.HashData(File.ReadAllBytes(databasePath)));
    }

    [Fact]
    public void ImportRejectsLegacyResourceProfilesThatDoNotMatchCurrentCharacterAttributes()
    {
        using var directory = new TemporaryDirectory();
        var legacyPath = Path.Combine(directory.Path, "legacy.json");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        var initial = PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior);
        var upgraded = new CharacterAttributes(7, initial.Strength, initial.Agility, initial.Endurance,
            initial.Willpower, initial.Rupture, initial.Dexterity, initial.Harmony);
        var player = new PlayerCharacter(EntityId.New(), PlayerClass.Warrior, upgraded);
        var legacyBaseStats = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(initial));
        using (var legacy = new JsonCombatTemporalStateStore(legacyPath))
        {
            legacy.Save(player);
            legacy.SaveEnergyState(PlayerEnergyState.Create(player.Id, legacyBaseStats.Resources));
            legacy.Register(CreateCombatant(player.Id, 80m, 25m));
            legacy.SaveAtRest();
        }

        Assert.Throws<InvalidDataException>(() => LegacyPlayerSaveImporter.ImportJsonFile(
            legacyPath, saveDirectory, "campaign", new AllowSaveAuthority()));
        Assert.False(Directory.Exists(saveDirectory) && Directory.GetFiles(saveDirectory, "*.sav").Length > 0);
    }

    [Fact]
    public void ImportRefusesToOverwriteAnExistingModularSlot()
    {
        using var directory = new TemporaryDirectory();
        var legacyPath = Path.Combine(directory.Path, "legacy.json");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        var player = CreatePlayer();
        using (var legacy = new JsonCombatTemporalStateStore(legacyPath))
        {
            legacy.Save(player);
            legacy.SaveAtRest();
        }

        LegacyPlayerSaveImporter.ImportJsonFile(
            legacyPath, saveDirectory, "campaign", new AllowSaveAuthority());

        Assert.Throws<InvalidOperationException>(() => LegacyPlayerSaveImporter.ImportJsonFile(
            legacyPath, saveDirectory, "campaign", new AllowSaveAuthority()));
    }

    [Fact]
    public void DeniedSafeSaveAuthorizationDoesNotCreateAPartialTargetSlot()
    {
        using var directory = new TemporaryDirectory();
        var legacyPath = Path.Combine(directory.Path, "legacy.json");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        var player = CreatePlayer();
        using (var legacy = new JsonCombatTemporalStateStore(legacyPath))
        {
            legacy.Save(player);
            legacy.SaveWallet(SoulWallet.Create(player.Id, 100));
            legacy.SaveAtRest();
        }

        Assert.Throws<InvalidOperationException>(() => LegacyPlayerSaveImporter.ImportJsonFile(
            legacyPath, saveDirectory, "campaign", new DenySaveAuthority()));
        Assert.False(Directory.Exists(saveDirectory) && Directory.GetFiles(saveDirectory, "*.sav").Length > 0);
    }

    [Fact]
    public void ImportRejectsOlderLegacySchemaWithoutPlayerCharactersInsteadOfCreatingAnEmptySlot()
    {
        using var directory = new TemporaryDirectory();
        var legacyPath = Path.Combine(directory.Path, "legacy-v5.json");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        File.WriteAllText(legacyPath,
            """{"SchemaVersion":5,"CurrentTick":12,"TicksPerSecond":60,"Combatants":[],"CommittedImpactIds":[],"PendingImpactOutbox":[]}""");

        Assert.Throws<InvalidDataException>(() => LegacyPlayerSaveImporter.ImportJsonFile(
            legacyPath, saveDirectory, "campaign", new AllowSaveAuthority()));
        Assert.False(Directory.Exists(saveDirectory) && Directory.GetFiles(saveDirectory, "*.sav").Length > 0);
    }

    [Fact]
    public void ImportRejectsLegacySnapshotsWithUndeliveredImpactEventsBeforeCreatingTarget()
    {
        using var directory = new TemporaryDirectory();
        var legacyPath = Path.Combine(directory.Path, "legacy.json");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        File.WriteAllText(legacyPath,
            """{"SchemaVersion":9,"CurrentTick":0,"Combatants":[],"PendingImpactOutbox":[{}]}""");

        Assert.Throws<InvalidOperationException>(() => LegacyPlayerSaveImporter.ImportJsonFile(
            legacyPath, saveDirectory, "campaign", new AllowSaveAuthority()));
        Assert.False(Directory.Exists(saveDirectory));
    }


    [Fact]
    public void JsonImportRefusesToReadASourceLockedByAnActiveCombatSession()
    {
        using var directory = new TemporaryDirectory();
        var legacyPath = Path.Combine(directory.Path, "legacy.json");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        File.WriteAllText(legacyPath, "{}");
        using var activeCombatLease = new FileStream(
            legacyPath + ".combat.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            LegacyPlayerSaveImporter.ImportJsonFile(
                legacyPath, saveDirectory, "campaign", new AllowSaveAuthority()));

        Assert.Contains("locked", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(saveDirectory) && Directory.GetFiles(saveDirectory, "*.sav").Length > 0);
    }

    [Fact]
    public void SqliteImportRefusesToReadASourceLockedByAnActiveCombatSession()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "legacy.sqlite3");
        var saveDirectory = Path.Combine(directory.Path, "modular");
        File.WriteAllBytes(databasePath, []);
        var slotHash = Convert.ToHexString(SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes("old-campaign")));
        using var activeCombatLease = new FileStream(
            databasePath + "." + slotHash + ".combat.lock",
            FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            LegacyPlayerSaveImporter.ImportSqliteSlot(
                databasePath, "old-campaign", saveDirectory, "campaign", new AllowSaveAuthority()));

        Assert.Contains("locked", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(saveDirectory) && Directory.GetFiles(saveDirectory, "*.sav").Length > 0);
    }

    private static PlayerCharacter CreatePlayer() =>
        new(EntityId.New(), PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));

    private static CombatTemporalState CreateCombatant(EntityId id, decimal vitality, decimal posture)
    {
        var statistics = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior)));
        var resources = new CombatantResourceFactory().Create(id, statistics.Resources);
        var changed = new CombatantResourceState(
            resources.Vitality.TrySetCurrentBarValue(vitality).Value,
            resources.TrySetPostureValue(posture).Value.Posture);
        return new CombatTemporalState(
            id, changed, statistics.Resources, 0m, 100m, 2m, SimulationInstant.Zero);
    }

    private sealed class DenySaveAuthority : IPlayerSaveSafetyAuthority
    {
        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() => PlayerSaveAuthorizationDecision.Rejected("not safe");
        public PlayerSaveAuthorizationDecision EvaluateRestSave() => PlayerSaveAuthorizationDecision.Rejected("not safe");
    }

    private sealed class AllowSaveAuthority : IPlayerSaveSafetyAuthority
    {
        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() => PlayerSaveAuthorizationDecision.Authorized();
        public PlayerSaveAuthorizationDecision EvaluateRestSave() => PlayerSaveAuthorizationDecision.Authorized();
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }
        public void Dispose()
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
        }
    }
}
