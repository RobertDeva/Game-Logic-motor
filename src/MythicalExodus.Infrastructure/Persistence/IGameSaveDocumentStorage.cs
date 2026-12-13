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
internal sealed class JsonFileGameSaveDocumentStorage : IGameSaveDocumentStorage
{
    private readonly string _filePath;

    public JsonFileGameSaveDocumentStorage(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = Path.GetFullPath(filePath);
    }

    public (string? Json, long Revision) Read() =>
        File.Exists(_filePath)
            ? (File.ReadAllText(_filePath), 1)
            : (null, 0);

    public long Write(string json, long expectedRevision)
    {
        ArgumentNullException.ThrowIfNull(json);
        var directory = Path.GetDirectoryName(_filePath)!;
        Directory.CreateDirectory(directory);
        AtomicJsonFileWriter.Write(_filePath, json, flushToDisk: true);
        return checked(expectedRevision + 1);
    }
}
