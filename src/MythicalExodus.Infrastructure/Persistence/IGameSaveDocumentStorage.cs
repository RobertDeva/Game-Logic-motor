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

    public (string? Json, long Revision) Read() =>
        File.Exists(_filePath)
            ? (File.ReadAllText(_filePath), 1)
            : (null, 0);

    public void AcquireCombatLease() => _combatLease.Acquire();

    public void ReleaseCombatLease() => _combatLease.Release();

    public long Write(string json, long expectedRevision)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var writeLease = _combatLease.AcquireForWrite();
        var directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);
        AtomicJsonFileWriter.Write(_filePath, json, flushToDisk: true);
        return checked(expectedRevision + 1);
    }
}

/// <summary>Coordinates an exclusive save-slot lease for the duration of a combat encounter.</summary>
internal interface IGameSaveCombatLeaseStorage
{
    void AcquireCombatLease();
    void ReleaseCombatLease();
}
