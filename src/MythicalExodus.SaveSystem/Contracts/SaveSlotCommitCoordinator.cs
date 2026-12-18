namespace MythicalExodus.SaveSystem.Contracts;

/// <summary>
/// Composes subsystem-owned sections and commits them as one complete slot snapshot.
/// The loaded revision is used as a compare-and-swap token, so a concurrent writer
/// cannot be silently overwritten while sections are being exported.
/// </summary>
public sealed class SaveSlotCommitCoordinator
{
    private readonly ISaveTransactionStore _store;
    private readonly SaveSectionExportRegistry _sectionRegistry;
    private readonly Func<DateTimeOffset> _utcNow;

    public SaveSlotCommitCoordinator(
        ISaveTransactionStore store,
        SaveSectionExportRegistry sectionRegistry,
        Func<DateTimeOffset>? utcNow = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _sectionRegistry = sectionRegistry ?? throw new ArgumentNullException(nameof(sectionRegistry));
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// Commits using a caller-retained revision token. This is required by long-lived
    /// session stores: reloading the latest revision immediately before commit would
    /// allow stale in-memory state to overwrite another process's newer snapshot.
    /// </summary>
    public async ValueTask<SaveTransactionResult> CommitAtRevisionAsync(
        SaveSlotId slotId,
        string gameId,
        string saveId,
        int formatVersion,
        long? expectedRevision,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sections = await _sectionRegistry.ExportAllAsync(cancellationToken).ConfigureAwait(false);
        var transaction = new SaveTransaction(
            slotId, gameId, saveId, formatVersion, _utcNow(), expectedRevision, sections);
        return await _store.CommitAsync(transaction, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Exports all registered sections and commits one complete snapshot.
    /// A revision conflict is returned to the caller; this coordinator never retries
    /// with a newly loaded revision because doing so could mask stale subsystem state.
    /// </summary>
    public async ValueTask<SaveTransactionResult> CommitAsync(
        SaveSlotId slotId,
        string gameId,
        string saveId,
        int formatVersion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var current = await _store.LoadAsync(slotId, cancellationToken).ConfigureAwait(false);
        var sections = await _sectionRegistry.ExportAllAsync(cancellationToken).ConfigureAwait(false);
        var transaction = new SaveTransaction(
            slotId,
            gameId,
            saveId,
            formatVersion,
            _utcNow(),
            current?.Revision,
            sections);

        return await _store.CommitAsync(transaction, cancellationToken).ConfigureAwait(false);
    }
}
