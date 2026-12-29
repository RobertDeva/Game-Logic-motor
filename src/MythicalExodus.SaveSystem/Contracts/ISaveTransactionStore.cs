namespace MythicalExodus.SaveSystem.Contracts;

/// <summary>
/// Durable boundary for player-resumable save data.
/// Implementations must atomically commit every section or leave the previous snapshot untouched.
/// </summary>
public interface ISaveTransactionStore
{
    /// <summary>Loads the last committed player save; operational runtime checkpoints are excluded.</summary>
    ValueTask<SaveSnapshot?> LoadAsync(
        SaveSlotId slotId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Commits a complete replacement snapshot.
    /// A null expected revision means the slot must not exist; otherwise it must match exactly.
    /// Revision conflicts must not modify any part of the stored snapshot.
    /// </summary>
    ValueTask<SaveTransactionResult> CommitAsync(
        SaveTransaction transaction,
        CancellationToken cancellationToken = default);
}
