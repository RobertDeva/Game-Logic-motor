namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// An OS-enforced exclusive lease shared by every process accessing the same save slot.
/// The owner may write while holding the lease; other instances cannot commit until it is released.
/// </summary>
internal sealed class GameSaveCombatLease
{
    private readonly string _lockPath;
    private FileStream? _heldStream;

    public GameSaveCombatLease(string lockPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lockPath);
        _lockPath = Path.GetFullPath(lockPath);
    }

    public void Acquire()
    {
        if (_heldStream is not null)
            throw new InvalidOperationException("This save store already owns the combat lease.");

        _heldStream = OpenExclusive();
    }

    public void Release()
    {
        _heldStream?.Dispose();
        _heldStream = null;
    }

    public IDisposable? AcquireForWrite()
    {
        if (_heldStream is not null)
            return null;

        return OpenExclusive();
    }

    private FileStream OpenExclusive()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_lockPath)!);
        try
        {
            return new FileStream(_lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException exception)
        {
            throw new InvalidOperationException(
                "The save slot is locked by another active combat or save transaction.",
                exception);
        }
    }
}
