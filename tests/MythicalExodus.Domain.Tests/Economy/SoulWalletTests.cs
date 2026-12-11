using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
namespace MythicalExodus.Domain.Tests.Economy;
public sealed class SoulWalletTests
{
    [Fact] public void Debit_CreatesNewRevisionWithoutMutatingOriginal()
    {
        var wallet=SoulWallet.Create(EntityId.New(),1000);
        var result=wallet.TryDebit(250);
        Assert.True(result.IsSuccess); Assert.Equal(1000L,wallet.Balance); Assert.Equal(0L,wallet.Revision);
        Assert.Equal(750L,result.Value.Balance); Assert.Equal(1L,result.Value.Revision);
    }
    [Fact] public void Debit_RejectsInvalidAndUnaffordableAmounts()
    {
        var wallet=SoulWallet.Create(EntityId.New(),100);
        Assert.Equal("souls.amount.invalid",wallet.TryDebit(0).Error!.Code);
        Assert.Equal("souls.amount.invalid",wallet.TryDebit(-1).Error!.Code);
        Assert.Equal("souls.insufficient_balance",wallet.TryDebit(101).Error!.Code);
    }
    [Fact] public void Credit_CreatesRevisionAndRejectsOverflow()
    {
        var wallet=SoulWallet.Create(EntityId.New(),100);
        var result=wallet.TryCredit(50); Assert.True(result.IsSuccess); Assert.Equal(150L,result.Value.Balance);
        Assert.Equal("souls.balance.overflow",SoulWallet.Create(EntityId.New(),1).TryCredit(long.MaxValue).Error!.Code);
    }
    [Fact] public void Restore_RejectsInvalidWalletState()
    {
        Assert.Throws<ArgumentException>(()=>SoulWallet.Restore(new EntityId(Guid.Empty),0,0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>SoulWallet.Restore(EntityId.New(),-1,0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>SoulWallet.Restore(EntityId.New(),0,-1));
    }
}
