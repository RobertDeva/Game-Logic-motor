using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
namespace MythicalExodus.Application.Economy;
public interface ISoulWalletRepository
{
    void SaveWallet(SoulWallet wallet);
    SoulWallet? LoadWallet(EntityId playerId);
    IReadOnlyList<SoulWallet> LoadAllWallets();
    bool DeleteWallet(EntityId playerId);
}
