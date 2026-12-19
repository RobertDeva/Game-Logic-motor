using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Economy;

/// <summary>
/// Credits player Souls only after the host verifies the reward event and the save
/// store atomically consumes its receipt alongside the wallet revision.
/// </summary>
public sealed class SoulRewardService
{
    private readonly ISoulWalletReader _wallets;
    private readonly IPlayerSoulRewardTransactionStore _transactions;
    private readonly ISoulRewardAuthority _authority;

    public SoulRewardService(
        ISoulWalletReader wallets,
        IPlayerSoulRewardTransactionStore transactions,
        ISoulRewardAuthority authority)
    {
        _wallets = wallets ?? throw new ArgumentNullException(nameof(wallets));
        _transactions = transactions ?? throw new ArgumentNullException(nameof(transactions));
        _authority = authority ?? throw new ArgumentNullException(nameof(authority));
    }

    public Result<SoulWallet> Credit(SoulRewardReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        var authorization = _authority.Evaluate(receipt);
        if (!authorization.IsAuthorized)
            return Failure("souls.reward.not_authorized",
                authorization.Reason ?? "The host did not authorize this Soul reward.");

        if (authorization.CanonicalRewardEventId is not { } canonicalEventId || canonicalEventId == Guid.Empty)
            return Failure("souls.reward.event_identity_missing",
                "The host did not provide a canonical identity for the authorized reward event.");

        var authorizedReceipt = receipt.WithCanonicalRewardEventId(canonicalEventId);
        var current = _wallets.LoadWallet(authorizedReceipt.PlayerId);
        if (current is null)
            return Failure("souls.wallet.not_found", "No Soul wallet exists for this player.");

        var credited = current.TryCredit(authorizedReceipt.Amount);
        if (credited.IsFailure)
            return Result<SoulWallet>.Failure(credited.Error!);

        if (!_transactions.TryCommitSoulReward(current, credited.Value, authorizedReceipt))
            return Failure("souls.reward.conflict",
                "The wallet changed or this reward receipt was already consumed. Reload and verify the reward result.");

        return Result<SoulWallet>.Success(credited.Value);
    }

    private static Result<SoulWallet> Failure(string code, string message) =>
        Result<SoulWallet>.Failure(new GameError(code, message));
}
