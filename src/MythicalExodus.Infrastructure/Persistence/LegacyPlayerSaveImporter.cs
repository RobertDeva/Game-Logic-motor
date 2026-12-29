using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Performs an explicit, one-way import of player-owned data from the transitional
/// JSON/SQLite aggregate into a modular player .sav slot. The legacy source is opened
/// through a read-only snapshot adapter and is never rewritten.
/// </summary>
public static class LegacyPlayerSaveImporter
{
    public static LegacyPlayerSaveImportResult ImportJsonFile(
        string legacyJsonPath,
        string saveDirectory,
        string targetSlotId,
        IPlayerSaveSafetyAuthority safetyAuthority)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(legacyJsonPath);
        var fullPath = Path.GetFullPath(legacyJsonPath);
        var sourceLease = new GameSaveCombatLease(fullPath + ".combat.lock");
        sourceLease.Acquire();
        try
        {
            var json = File.ReadAllText(fullPath);
            EnsureNoPendingImpactOutbox(json);
            using var legacy = new LegacySnapshotReader(json, revision: 1);
            return Import(legacy, saveDirectory, targetSlotId, safetyAuthority);
        }
        finally
        {
            sourceLease.Release();
        }
    }

    public static LegacyPlayerSaveImportResult ImportSqliteSlot(
        string databasePath,
        string sourceSlotId,
        string saveDirectory,
        string targetSlotId,
        IPlayerSaveSafetyAuthority safetyAuthority)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceSlotId);
        var fullPath = Path.GetFullPath(databasePath);
        var slotHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sourceSlotId)));
        var sourceLease = new GameSaveCombatLease(fullPath + "." + slotHash + ".combat.lock");
        sourceLease.Acquire();
        try
        {
            var (json, revision) = ReadSqliteSlot(fullPath, sourceSlotId);
            EnsureNoPendingImpactOutbox(json);
            using var legacy = new LegacySnapshotReader(json, revision);
            return Import(legacy, saveDirectory, targetSlotId, safetyAuthority);
        }
        finally
        {
            sourceLease.Release();
        }
    }

    private static LegacyPlayerSaveImportResult Import(
        LegacySnapshotReader legacy,
        string saveDirectory,
        string targetSlotId,
        IPlayerSaveSafetyAuthority safetyAuthority)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(saveDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetSlotId);
        ArgumentNullException.ThrowIfNull(safetyAuthority);

        if (legacy.IsCombatInProgress)
            throw new InvalidOperationException("A legacy save cannot be imported while its source runtime is in combat.");

        var characters = legacy.LoadAll();
        if (characters.Count == 0)
            throw new InvalidDataException("The legacy save contains no player characters to import; an empty modular slot will not be created.");
        var characterIds = characters.Select(character => character.Id).ToHashSet();
        var wallets = legacy.LoadAllWallets();
        var energies = legacy.LoadAllEnergyStates();
        if (wallets.Any(wallet => !characterIds.Contains(wallet.PlayerId)))
            throw new InvalidDataException("The legacy save contains a Soul wallet without a matching player character.");
        if (energies.Any(state => !characterIds.Contains(state.PlayerId)))
            throw new InvalidDataException("The legacy save contains an energy state without a matching player character.");

        var charactersById = characters.ToDictionary(character => character.Id);
        var calculator = new DerivedStatisticsCalculator();
        var contractFactory = new DerivedStatisticsContractFactory();
        foreach (var energy in energies)
        {
            var character = charactersById[energy.PlayerId];
            var expectedStats = contractFactory.Create(calculator.Calculate(character.Attributes)).Resources;
            ValidateEnergyProfile(energy, expectedStats);
        }

        // The reader's player-only load policy already removes enemy/NPC combatants.
        // Only Vitality and Posture are projected; encounter metadata is not copied.
        var resourceFactory = new CombatantResourceFactory();
        var survivalStates = legacy.GetAllCombatants()
            .Where(state => characterIds.Contains(state.EntityId))
            .Select(state =>
            {
                var character = charactersById[state.EntityId];
                var expectedStats = contractFactory.Create(calculator.Calculate(character.Attributes)).Resources;
                var expectedResources = resourceFactory.Create(character.Id, expectedStats);
                ValidateSurvivalProfile(state.Resources, expectedResources);
                return new PlayerCombatSurvivalState(state.EntityId, state.Resources, revision: 0);
            })
            .ToArray();

        var transactionStore = new JsonFileSaveTransactionStore(saveDirectory);
        var slot = new SaveSlotId(targetSlotId);
        var existing = transactionStore.LoadAsync(slot).AsTask().GetAwaiter().GetResult();
        if (existing is not null)
            throw new InvalidOperationException($"Target player save slot '{targetSlotId}' already exists; import never overwrites an existing .sav.");

        var playerStore = new JsonPlayerSaveStateStore(transactionStore, slot, safetyAuthority, requireEmptySlot: true);
        foreach (var character in characters) playerStore.Save(character);
        foreach (var wallet in wallets) playerStore.SaveWallet(wallet);
        foreach (var energy in energies) playerStore.SaveEnergyState(energy);
        foreach (var survival in survivalStates) playerStore.SaveCombatSurvivalState(survival);

        // One authorized complete snapshot. A denied save or CAS conflict leaves no partial slot.
        playerStore.SaveAtRest();

        return new LegacyPlayerSaveImportResult(
            characters.Count,
            wallets.Count,
            energies.Count,
            survivalStates.Length,
            transactionStore.LoadAsync(slot).AsTask().GetAwaiter().GetResult()?.Revision
                ?? throw new InvalidOperationException("The imported player snapshot was not readable after commit."));
    }

    private static void ValidateEnergyProfile(PlayerEnergyState actual, ResourceStatisticsContract expected)
    {
        var maxima = new Dictionary<PlayerEnergyType, decimal>
        {
            [PlayerEnergyType.Aura] = expected.MaximumAura.Value,
            [PlayerEnergyType.Mana] = expected.MaximumMana.Value,
            [PlayerEnergyType.Prana] = expected.MaximumPrana.Value,
            [PlayerEnergyType.NaturalEnergy] = expected.MaximumNaturalEnergy.Value,
            [PlayerEnergyType.AstralPower] = expected.MaximumAstralPower.Value,
            [PlayerEnergyType.AbyssalEnergy] = expected.MaximumAbyssalEnergy.Value
        };

        foreach (var (energyType, maximum) in maxima)
        {
            var pool = actual.GetPool(energyType);
            if (pool.Maximum != maximum)
                throw new InvalidDataException(
                    $"Legacy energy profile '{energyType}' for player '{actual.PlayerId}' does not match the current derived-statistics definition.");
        }
    }

    private static void ValidateSurvivalProfile(
        CombatantResourceState actual,
        CombatantResourceState expected)
    {
        if (actual.Posture.Id != expected.Posture.Id ||
            actual.Posture.Maximum != expected.Posture.Maximum)
            throw new InvalidDataException("The legacy player Posture profile does not match the current derived-statistics definition.");

        var actualBars = actual.Vitality.Bars;
        var expectedBars = expected.Vitality.Bars;
        if (actualBars.Count > expectedBars.Count)
            throw new InvalidDataException("The legacy player Vitality profile contains more bars than the current definition.");

        var expectedSuffix = expectedBars.Skip(expectedBars.Count - actualBars.Count).ToArray();
        if (!expectedSuffix.Select(bar => bar.Id).SequenceEqual(actualBars.Select(bar => bar.Id)) ||
            !expectedSuffix.Select(bar => bar.Maximum).SequenceEqual(actualBars.Select(bar => bar.Maximum)))
            throw new InvalidDataException("The legacy player Vitality profile does not match the current derived-statistics definition.");
    }

    private static void EnsureNoPendingImpactOutbox(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("The legacy save root must be a JSON object.");

        if (document.RootElement.TryGetProperty("PendingImpactOutbox", out var outbox) &&
            outbox.ValueKind == JsonValueKind.Array &&
            outbox.GetArrayLength() > 0)
            throw new InvalidOperationException(
                "The legacy save contains undelivered combat-impact events. Resolve them in the legacy runtime before importing player progression.");
    }

    private static (string Json, long Revision) ReadSqliteSlot(string databasePath, string slotId)
    {
        var fullPath = Path.GetFullPath(databasePath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("The legacy SQLite save database does not exist.", fullPath);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Private,
            Pooling = false
        }.ToString();

        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT PayloadJson, Revision FROM GameSaveSlots WHERE SlotId = $slotId;";
        command.Parameters.AddWithValue("$slotId", slotId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException($"Legacy SQLite slot '{slotId}' does not exist.");
        var json = reader.GetString(0);
        var revision = reader.GetInt64(1);
        if (revision <= 0)
            throw new InvalidDataException("The legacy SQLite slot has an invalid storage revision.");
        return (json, revision);
    }

    private sealed class LegacySnapshotReader : JsonCombatTemporalStateStore
    {
        public LegacySnapshotReader(string json, long revision)
            : base(new ReadOnlySnapshotDocumentStorage(json, revision), playerOnlyPersistence: true)
        {
        }
    }

    private sealed class ReadOnlySnapshotDocumentStorage(string json, long revision)
        : IGameSaveDocumentStorage, IGameSaveCombatLeaseStorage
    {
        public (string? Json, long Revision) Read() => (json, revision);
        public long Write(string json, long expectedRevision) =>
            throw new NotSupportedException("Legacy import sources are read-only.");
        public void AcquireCombatLease() =>
            throw new NotSupportedException("Legacy import sources are read-only.");
        public void ReleaseCombatLease() { }
    }
}

public sealed record LegacyPlayerSaveImportResult(
    int ImportedCharacters,
    int ImportedSoulWallets,
    int ImportedEnergyStates,
    int ImportedCombatSurvivalStates,
    long TargetRevision);
