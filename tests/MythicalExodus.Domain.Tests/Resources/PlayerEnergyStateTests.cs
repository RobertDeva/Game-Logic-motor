using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Resources;

public sealed class PlayerEnergyStateTests
{
    private static (EntityId PlayerId, ResourceStatisticsContract Statistics, PlayerEnergyState State) CreateState()
    {
        var playerId=EntityId.New();
        var attributes=PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior);
        var contracts=new DerivedStatisticsContractFactory().Create(new DerivedStatisticsCalculator().Calculate(attributes));
        return(playerId,contracts.Resources,PlayerEnergyState.Create(playerId,contracts.Resources));
    }

    [Fact]
    public void Restore_RejectsResourcePoolsOwnedByAnotherPlayer()
    {
        var (playerId, statistics, state) = CreateState();
        var other = PlayerEnergyState.Create(EntityId.New(), statistics);
        Assert.Throws<ArgumentException>(() => PlayerEnergyState.Restore(
            playerId,
            state.Revision,
            other.Aura,
            state.Mana,
            state.Prana,
            state.NaturalEnergy,
            state.NaturalEnergyUnlocked,
            state.AstralPower,
            state.AstralPowerUnlocked,
            state.AbyssalEnergy,
            state.AbyssalEnergyUnlocked));
    }

    [Fact] public void Create_StartsBasicFullAndHigherLockedAtZero()
    {
        var(_,stats,state)=CreateState();
        Assert.Equal(stats.MaximumAura.Value,state.Aura.Current);
        Assert.Equal(stats.MaximumMana.Value,state.Mana.Current);
        Assert.Equal(stats.MaximumPrana.Value,state.Prana.Current);
        Assert.Equal(0m,state.NaturalEnergy.Current); Assert.Equal(0m,state.AstralPower.Current); Assert.Equal(0m,state.AbyssalEnergy.Current);
        Assert.True(state.IsUnlocked(PlayerEnergyType.Aura)); Assert.True(state.IsUnlocked(PlayerEnergyType.Mana)); Assert.True(state.IsUnlocked(PlayerEnergyType.Prana));
        Assert.False(state.IsUnlocked(PlayerEnergyType.NaturalEnergy)); Assert.False(state.IsUnlocked(PlayerEnergyType.AstralPower)); Assert.False(state.IsUnlocked(PlayerEnergyType.AbyssalEnergy));
    }

    [Fact] public void Spend_CreatesNewRevisionWithoutMutatingPreviousState()
    {
        var(_,_,state)=CreateState(); var result=state.TrySpend(PlayerEnergyType.Aura,25m);
        Assert.True(result.IsSuccess); Assert.Equal(state.Aura.Maximum,state.Aura.Current);
        Assert.Equal(state.Aura.Maximum-25m,result.Value.Aura.Current); Assert.Equal(1L,result.Value.Revision);
    }

    [Fact] public void Spend_RejectsLockedInsufficientAndInvalidAmounts()
    {
        var(_,_,state)=CreateState();
        Assert.Equal("energy.locked",state.TrySpend(PlayerEnergyType.NaturalEnergy,1m).Error!.Code);
        Assert.Equal("energy.insufficient",state.TrySpend(PlayerEnergyType.Aura,state.Aura.Maximum+1m).Error!.Code);
        Assert.Equal("energy.amount.invalid",state.TrySpend(PlayerEnergyType.Mana,0m).Error!.Code);
    }

    [Fact] public void Unlock_RequiresExplicitInitialValue()
    {
        var(_,_,state)=CreateState(); var result=state.TryUnlock(PlayerEnergyType.NaturalEnergy,10m);
        Assert.True(result.IsSuccess); Assert.True(result.Value.NaturalEnergyUnlocked);
        Assert.Equal(10m,result.Value.NaturalEnergy.Current); Assert.False(result.Value.AstralPowerUnlocked);
        Assert.Equal("energy.already_basic",state.TryUnlock(PlayerEnergyType.Aura,1m).Error!.Code);
    }

    [Fact] public void RestRefillsOnlyUnlockedPools()
    {
        var(_,_,state)=CreateState(); var spent=state.TrySpend(PlayerEnergyType.Aura,20m).Value;
        var unlocked=spent.TryUnlock(PlayerEnergyType.AstralPower,5m).Value;
        var depleted=unlocked.TrySpend(PlayerEnergyType.AstralPower,2m).Value;
        var rested=depleted.TryRestoreAtRest();
        Assert.True(rested.IsSuccess); Assert.Equal(rested.Value.Aura.Maximum,rested.Value.Aura.Current);
        Assert.Equal(rested.Value.AstralPower.Maximum,rested.Value.AstralPower.Current);
        Assert.Equal(0m,rested.Value.NaturalEnergy.Current); Assert.False(rested.Value.NaturalEnergyUnlocked);
    }

    [Fact] public void ConsumableRestoration_RejectsLockedAndOverfill()
    {
        var(_,_,state)=CreateState();
        Assert.Equal("energy.locked",state.TryRestoreFromConsumable(PlayerEnergyType.NaturalEnergy,1m).Error!.Code);
        Assert.Equal("energy.restore.exceeds_maximum",state.TryRestoreFromConsumable(PlayerEnergyType.Aura,state.Aura.Maximum+1m).Error!.Code);
        var spent=state.TrySpend(PlayerEnergyType.Aura,10m).Value;
        Assert.Equal(10m,spent.TryRestoreFromConsumable(PlayerEnergyType.Aura,10m).Value.Aura.Current-spent.Aura.Current);
    }

    [Fact] public void ReconfigureRequiresExplicitValuesAndPreservesUnlockState()
    {
        var(_,stats,state)=CreateState(); var unlocked=state.TryUnlock(PlayerEnergyType.NaturalEnergy,5m).Value;
        var currents=Enum.GetValues<PlayerEnergyType>().ToDictionary(e=>e,e=>unlocked.GetPool(e).Current);
        var changed=stats with { MaximumAura=new DerivedValue<EnergyUnitsUnit>(stats.MaximumAura.Value+10m) };
        var result=unlocked.TryReconfigure(changed,currents);
        Assert.True(result.IsSuccess); Assert.Equal(unlocked.Aura.Maximum+10m,result.Value.Aura.Maximum);
        Assert.Equal(unlocked.Aura.Current,result.Value.Aura.Current); Assert.True(result.Value.NaturalEnergyUnlocked);
        Assert.Equal(5m,result.Value.NaturalEnergy.Current);
    }
}
