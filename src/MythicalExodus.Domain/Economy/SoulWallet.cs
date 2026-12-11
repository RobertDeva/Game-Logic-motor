using MythicalExodus.Domain.Primitives;
namespace MythicalExodus.Domain.Economy;
public sealed record SoulWallet
{
    private SoulWallet(EntityId playerId, long balance, long revision)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A Soul wallet requires a valid player identifier.", nameof(playerId));
        ArgumentOutOfRangeException.ThrowIfNegative(balance);
        ArgumentOutOfRangeException.ThrowIfNegative(revision);
        PlayerId = playerId; Balance = balance; Revision = revision;
    }
    public EntityId PlayerId { get; }
    public long Balance { get; }
    public long Revision { get; }
    public static SoulWallet Create(EntityId playerId, long initialBalance = 0) => new(playerId, initialBalance, 0);
    public static SoulWallet Restore(EntityId playerId, long balance, long revision) => new(playerId, balance, revision);
    public Result<SoulWallet> TryDebit(long amount)
    {
        if (amount <= 0) return Result<SoulWallet>.Failure(new GameError("souls.amount.invalid", "A Soul debit must be greater than zero."));
        if (Balance < amount) return Result<SoulWallet>.Failure(new GameError("souls.insufficient_balance", "The Soul wallet does not contain enough currency for this operation."));
        if (Revision == long.MaxValue) return Result<SoulWallet>.Failure(new GameError("souls.revision.exhausted", "The Soul wallet revision cannot be advanced further."));
        return Result<SoulWallet>.Success(new SoulWallet(PlayerId, Balance - amount, Revision + 1));
    }
    public Result<SoulWallet> TryCredit(long amount)
    {
        if (amount <= 0) return Result<SoulWallet>.Failure(new GameError("souls.amount.invalid", "A Soul credit must be greater than zero."));
        if (Revision == long.MaxValue) return Result<SoulWallet>.Failure(new GameError("souls.revision.exhausted", "The Soul wallet revision cannot be advanced further."));
        if (amount > long.MaxValue - Balance) return Result<SoulWallet>.Failure(new GameError("souls.balance.overflow", "The Soul wallet balance would exceed its supported range."));
        return Result<SoulWallet>.Success(new SoulWallet(PlayerId, Balance + amount, Revision + 1));
    }
}
