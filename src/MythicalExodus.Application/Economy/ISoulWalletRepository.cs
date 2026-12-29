using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
namespace MythicalExodus.Application.Economy;
public interface ISoulWalletRepository : ISoulWalletReader
{
    void SaveWallet(SoulWallet wallet);
    bool DeleteWallet(EntityId playerId);
}
