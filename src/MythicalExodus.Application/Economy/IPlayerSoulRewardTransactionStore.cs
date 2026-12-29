using MythicalExodus.Domain.Economy;

namespace MythicalExodus.Application.Economy;

/// <summary>
/// Atomic wallet-credit boundary. Implementations must persist the new wallet and
/// receipt together, reject stale wallet snapshots and reject receipt-ID reuse.
/// </summary>
public interface IPlayerSoulRewardTransactionStore
{
    bool TryCommitSoulReward(
        SoulWallet expectedWallet,
        SoulWallet updatedWallet,
        SoulRewardReceipt receipt);
}
