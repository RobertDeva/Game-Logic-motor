using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Stores one complete versioned game-save document. Implementations must reject writes
/// when the caller's revision is stale so separate runtime instances cannot overwrite
/// newer authoritative state with an old in-memory snapshot.
/// </summary>
public interface IGameSaveDocumentStorage
{
    (string? Json, long Revision) Read();

    long Write(string json, long expectedRevision);
}

/// <summary>Legacy single-file document storage retained for compatibility and migration tests.</summary>
internal sealed class JsonFileGameSaveDocumentStorage : IGameSaveDocumentStorage, IGameSaveCombatLeaseStorage
{
    private readonly string _filePath;
    private readonly GameSaveCombatLease _combatLease;

    public JsonFileGameSaveDocumentStorage(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = Path.GetFullPath(filePath);
        _combatLease = new GameSaveCombatLease(_filePath + ".combat.lock");
    }

    public (string? Json, long Revision) Read()
    {
        if (!File.Exists(_filePath))
            return (null, 0);

        var json = File.ReadAllText(_filePath);
        return (json, ReadRevision(json));
    }

    public void AcquireCombatLease() => _combatLease.Acquire();

    public void ReleaseCombatLease() => _combatLease.Release();

    public long Write(string json, long expectedRevision)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var writeLease = _combatLease.AcquireForWrite();
        var currentRevision = File.Exists(_filePath)
            ? ReadRevision(File.ReadAllText(_filePath))
            : 0;
        if (currentRevision != expectedRevision)
            throw new InvalidOperationException("The JSON save changed in another runtime instance. Reopen the slot before writing again.");

        var nextRevision = checked(expectedRevision + 1);
        using (var document = System.Text.Json.JsonDocument.Parse(json))
        {
            if (!document.RootElement.TryGetProperty("StorageRevision", out var revisionElement) ||
                !revisionElement.TryGetInt64(out var payloadRevision) ||
                payloadRevision != nextRevision)
                throw new InvalidOperationException("The JSON save payload must carry the next monotonic storage revision.");
        }

        var directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);
        AtomicJsonFileWriter.Write(_filePath, json, flushToDisk: true);
        return nextRevision;
    }

    private static long ReadRevision(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("StorageRevision", out var revisionElement) &&
               revisionElement.TryGetInt64(out var revision) && revision > 0
            ? revision
            : 1; // Legacy JSON documents predate the explicit storage revision.
    }
}

/// <summary>Coordinates an exclusive save-slot lease for the duration of a combat encounter.</summary>
internal interface IGameSaveCombatLeaseStorage
{
    void AcquireCombatLease();
    void ReleaseCombatLease();
}

/// <summary>Provides an exclusive process-wide combat lease for a modular player save slot.</summary>
internal interface IPlayerSaveCombatLeaseStorage
{
    void AcquireCombatLease(SaveSlotId slotId);
    void ReleaseCombatLease(SaveSlotId slotId);
}
