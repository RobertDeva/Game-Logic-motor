using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Read-only export boundary for the durable impact idempotency ledger.
/// Receipts are retained independently of pending outbox delivery.
/// A null fingerprint is allowed only to preserve legacy receipts that predate fingerprints.
/// </summary>
public interface ICombatImpactLedgerSnapshotSource
{
    IReadOnlyList<CombatImpactReceipt> GetCommittedImpactReceipts();

    IReadOnlyList<CombatImpactOutboxEntry> GetPendingImpactOutbox();
}

public sealed record CombatImpactReceipt(Guid ImpactId, string? RequestFingerprint);
