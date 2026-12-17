using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Read-only inspection boundary for the legacy encounter-local impact ledger.
/// This interface does not authorize exporting the ledger into a player save.
/// Receipts are retained independently of pending outbox delivery within the legacy store.
/// A null fingerprint is allowed only to inspect legacy receipts that predate fingerprints.
/// </summary>
public interface ICombatImpactLedgerSnapshotSource
{
    IReadOnlyList<CombatImpactReceipt> GetCommittedImpactReceipts();

    IReadOnlyList<CombatImpactOutboxEntry> GetPendingImpactOutbox();
}

public sealed record CombatImpactReceipt(Guid ImpactId, string? RequestFingerprint);
