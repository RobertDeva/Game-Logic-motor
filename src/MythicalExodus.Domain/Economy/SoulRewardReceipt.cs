using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Economy;

/// <summary>
/// Idempotency record for one host-authorized Soul reward. Receipt IDs are globally
/// unique within a save slot and are committed atomically with the wallet credit.
/// </summary>
public sealed record SoulRewardReceipt
{
    public SoulRewardReceipt(Guid receiptId, EntityId playerId, SoulRewardSource source, long amount)
    {
        if (receiptId == Guid.Empty)
            throw new ArgumentException("A reward receipt requires a non-empty identifier.", nameof(receiptId));
        if (playerId.IsEmpty)
            throw new ArgumentException("A reward receipt requires a valid player identifier.", nameof(playerId));
        if (!Enum.IsDefined(source))
            throw new ArgumentOutOfRangeException(nameof(source));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        ReceiptId = receiptId;
        PlayerId = playerId;
        Source = source;
        Amount = amount;
    }

    public Guid ReceiptId { get; }
    public EntityId PlayerId { get; }
    public SoulRewardSource Source { get; }
    public long Amount { get; }
}
