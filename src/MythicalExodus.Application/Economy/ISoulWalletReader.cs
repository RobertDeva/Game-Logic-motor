using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Economy;

/// <summary>
/// Read-only view of player Soul wallets. Mutation belongs to trusted application
/// commands; runtime consumers must not receive the persistence repository.
/// </summary>
public interface ISoulWalletReader
{
    SoulWallet? LoadWallet(EntityId playerId);
    IReadOnlyList<SoulWallet> LoadAllWallets();
}
