using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Economy;

/// <summary>
/// Idempotency record for one host-authorized Soul reward. Receipt IDs identify
/// submissions; RewardEventId is the canonical host-verified gameplay event.
/// Both are unique within a save slot and committed atomically with the wallet credit.
/// </summary>
public sealed record SoulRewardReceipt
{
    public SoulRewardReceipt(Guid receiptId, EntityId playerId, SoulRewardSource source, long amount)
        : this(receiptId, receiptId, playerId, source, amount)
    {
    }

    public SoulRewardReceipt(
        Guid receiptId,
        Guid rewardEventId,
        EntityId playerId,
        SoulRewardSource source,
        long amount)
    {
        if (receiptId == Guid.Empty)
            throw new ArgumentException("A reward receipt requires a non-empty identifier.", nameof(receiptId));
        if (rewardEventId == Guid.Empty)
            throw new ArgumentException("A reward receipt requires a canonical reward-event identifier.", nameof(rewardEventId));
        if (playerId.IsEmpty)
            throw new ArgumentException("A reward receipt requires a valid player identifier.", nameof(playerId));
        if (!Enum.IsDefined(source))
            throw new ArgumentOutOfRangeException(nameof(source));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        ReceiptId = receiptId;
        RewardEventId = rewardEventId;
        PlayerId = playerId;
        Source = source;
        Amount = amount;
    }

    public Guid ReceiptId { get; }
    public Guid RewardEventId { get; }
    public EntityId PlayerId { get; }
    public SoulRewardSource Source { get; }
    public long Amount { get; }

    public SoulRewardReceipt WithCanonicalRewardEventId(Guid rewardEventId) =>
        new(ReceiptId, rewardEventId, PlayerId, Source, Amount);
}
