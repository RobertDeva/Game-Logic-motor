using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// SQLite-backed storage for one named save slot. The complete versioned document is
/// committed in one transaction; revision compare-and-swap prevents stale runtime
/// instances from replacing a newer slot snapshot.
/// </summary>
internal sealed class SqliteGameSaveDocumentStorage : IGameSaveDocumentStorage, IGameSaveCombatLeaseStorage
{
    private readonly string _connectionString;
    private readonly GameSaveCombatLease _combatLease;
    private readonly string _slotId;
    private readonly string? _legacyJsonPath;

    public SqliteGameSaveDocumentStorage(string databasePath, string slotId, string? legacyJsonPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        if (!string.Equals(slotId, slotId.Trim(), StringComparison.Ordinal) || slotId.Length > 128)
            throw new ArgumentException("A save-slot identifier must be 1–128 characters and cannot have surrounding whitespace.", nameof(slotId));

        var fullPath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        }.ToString();
        _slotId = slotId;
        var slotHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(slotId)));
        _combatLease = new GameSaveCombatLease(fullPath + "." + slotHash + ".combat.lock");
        _legacyJsonPath = string.IsNullOrWhiteSpace(legacyJsonPath) ? null : Path.GetFullPath(legacyJsonPath);

        using var connection = OpenConnection();
        using (var journal = connection.CreateCommand())
        {
            journal.CommandText = "PRAGMA journal_mode = WAL;";
            journal.ExecuteNonQuery();
        }

        using var schema = connection.CreateCommand();
        schema.CommandText = """
            CREATE TABLE IF NOT EXISTS GameSaveSlots (
                SlotId TEXT NOT NULL PRIMARY KEY,
                PayloadJson TEXT NOT NULL,
                Revision INTEGER NOT NULL CHECK (Revision > 0),
                UpdatedAtUtc TEXT NOT NULL
            );
            """;
        schema.ExecuteNonQuery();
    }

    public (string? Json, long Revision) Read()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT PayloadJson, Revision FROM GameSaveSlots WHERE SlotId = $slotId;";
        command.Parameters.AddWithValue("$slotId", _slotId);
        using var reader = command.ExecuteReader();
        if (reader.Read())
            return (reader.GetString(0), reader.GetInt64(1));

        // The legacy file is only offered to the shared store. It is imported after
        // the complete schema/domain validation succeeds, and is never deleted here.
        return _legacyJsonPath is not null && File.Exists(_legacyJsonPath)
            ? (File.ReadAllText(_legacyJsonPath), 0)
            : (null, 0);
    }

    public void AcquireCombatLease() => _combatLease.Acquire();

    public void ReleaseCombatLease() => _combatLease.Release();

    public long Write(string json, long expectedRevision)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var writeLease = _combatLease.AcquireForWrite();
        if (expectedRevision < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedRevision));

        var nextRevision = checked(expectedRevision + 1);
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;

        if (expectedRevision == 0)
        {
            command.CommandText = """
                INSERT INTO GameSaveSlots (SlotId, PayloadJson, Revision, UpdatedAtUtc)
                VALUES ($slotId, $payload, $revision, $updatedAtUtc);
                """;
        }
        else
        {
            command.CommandText = """
                UPDATE GameSaveSlots
                SET PayloadJson = $payload, Revision = $revision, UpdatedAtUtc = $updatedAtUtc
                WHERE SlotId = $slotId AND Revision = $expectedRevision;
                """;
            command.Parameters.AddWithValue("$expectedRevision", expectedRevision);
        }

        command.Parameters.AddWithValue("$slotId", _slotId);
        command.Parameters.AddWithValue("$payload", json);
        command.Parameters.AddWithValue("$revision", nextRevision);
        command.Parameters.AddWithValue("$updatedAtUtc", DateTimeOffset.UtcNow.ToString("O"));
        int affected;
        try
        {
            affected = command.ExecuteNonQuery();
        }
        catch (SqliteException exception) when (expectedRevision == 0 && exception.SqliteErrorCode == 19)
        {
            throw new InvalidOperationException(
                $"Save slot '{_slotId}' was created by another runtime instance. Reopen the slot before writing again.",
                exception);
        }

        if (affected != 1)
            throw new InvalidOperationException(
                $"Save slot '{_slotId}' changed in another runtime instance. Reopen the slot before writing again.");

        transaction.Commit();
        return nextRevision;
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var busyTimeout = connection.CreateCommand();
        busyTimeout.CommandText = "PRAGMA busy_timeout = 5000;";
        busyTimeout.ExecuteNonQuery();
        using var foreignKeys = connection.CreateCommand();
        foreignKeys.CommandText = "PRAGMA foreign_keys = ON;";
        foreignKeys.ExecuteNonQuery();
        return connection;
    }
}

/// <summary>
/// SQLite save store. Each instance is bound to exactly one independent slot.
/// Existing JSON saves can be supplied once as a migration source.
/// </summary>
public sealed class SqliteCombatTemporalStateStore : JsonCombatTemporalStateStore
{
    public SqliteCombatTemporalStateStore(
        string databasePath,
        string slotId = "default",
        string? legacyJsonPath = null,
        bool playerOnlyPersistence = false)
        : base(new SqliteGameSaveDocumentStorage(databasePath, slotId, legacyJsonPath), playerOnlyPersistence)
    {
    }
}
