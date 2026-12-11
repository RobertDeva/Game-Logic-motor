using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Resources;

/// <summary>Immutable player energy state. Basic pools are unlocked at creation; higher pools require specialization unlocks.</summary>
public sealed record PlayerEnergyState
{
    private PlayerEnergyState(EntityId playerId, long revision, ResourcePool aura, ResourcePool mana,
        ResourcePool prana, ResourcePool naturalEnergy, bool naturalUnlocked,
        ResourcePool astralPower, bool astralUnlocked, ResourcePool abyssalEnergy, bool abyssalUnlocked)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A player energy state requires a valid player identifier.", nameof(playerId));
        ArgumentOutOfRangeException.ThrowIfNegative(revision);
        var pools = new[] { aura, mana, prana, naturalEnergy, astralPower, abyssalEnergy };
        if (pools.Any(pool => pool is null)) throw new ArgumentException("Every energy pool is required.");
        if (pools.Select(pool => pool.Id).Distinct().Count() != pools.Length)
            throw new ArgumentException("Every energy type must have a distinct resource identifier.");
        var expectedIds = new[]
        {
            (PlayerEnergyType.Aura, aura), (PlayerEnergyType.Mana, mana), (PlayerEnergyType.Prana, prana),
            (PlayerEnergyType.NaturalEnergy, naturalEnergy), (PlayerEnergyType.AstralPower, astralPower),
            (PlayerEnergyType.AbyssalEnergy, abyssalEnergy)
        };
        if (expectedIds.Any(item => item.Item2.Id != ResourceIdFor(playerId, item.Item1)))
            throw new ArgumentException("Energy pool identifiers must be deterministic and owned by this player.");
        if ((!naturalUnlocked && naturalEnergy.Current != 0m) ||
            (!astralUnlocked && astralPower.Current != 0m) ||
            (!abyssalUnlocked && abyssalEnergy.Current != 0m))
            throw new ArgumentException("A locked higher-energy pool must have zero current energy.");
        PlayerId=playerId; Revision=revision; Aura=aura; Mana=mana; Prana=prana;
        NaturalEnergy=naturalEnergy; NaturalEnergyUnlocked=naturalUnlocked;
        AstralPower=astralPower; AstralPowerUnlocked=astralUnlocked;
        AbyssalEnergy=abyssalEnergy; AbyssalEnergyUnlocked=abyssalUnlocked;
    }

    public EntityId PlayerId { get; }
    public long Revision { get; }
    public ResourcePool Aura { get; }
    public ResourcePool Mana { get; }
    public ResourcePool Prana { get; }
    public ResourcePool NaturalEnergy { get; }
    public bool NaturalEnergyUnlocked { get; }
    public ResourcePool AstralPower { get; }
    public bool AstralPowerUnlocked { get; }
    public ResourcePool AbyssalEnergy { get; }
    public bool AbyssalEnergyUnlocked { get; }

    public static PlayerEnergyState Create(EntityId playerId, ResourceStatisticsContract stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        return new PlayerEnergyState(playerId,0,
            Pool(playerId,PlayerEnergyType.Aura,stats.MaximumAura.Value,stats.MaximumAura.Value),
            Pool(playerId,PlayerEnergyType.Mana,stats.MaximumMana.Value,stats.MaximumMana.Value),
            Pool(playerId,PlayerEnergyType.Prana,stats.MaximumPrana.Value,stats.MaximumPrana.Value),
            Pool(playerId,PlayerEnergyType.NaturalEnergy,0m,stats.MaximumNaturalEnergy.Value),false,
            Pool(playerId,PlayerEnergyType.AstralPower,0m,stats.MaximumAstralPower.Value),false,
            Pool(playerId,PlayerEnergyType.AbyssalEnergy,0m,stats.MaximumAbyssalEnergy.Value),false);
    }

    public static PlayerEnergyState Restore(EntityId playerId,long revision,ResourcePool aura,ResourcePool mana,
        ResourcePool prana,ResourcePool naturalEnergy,bool naturalUnlocked,ResourcePool astralPower,bool astralUnlocked,
        ResourcePool abyssalEnergy,bool abyssalUnlocked) =>
        new(playerId,revision,aura,mana,prana,naturalEnergy,naturalUnlocked,astralPower,astralUnlocked,abyssalEnergy,abyssalUnlocked);

    public ResourcePool GetPool(PlayerEnergyType energy) => energy switch
    {
        PlayerEnergyType.Aura=>Aura, PlayerEnergyType.Mana=>Mana, PlayerEnergyType.Prana=>Prana,
        PlayerEnergyType.NaturalEnergy=>NaturalEnergy, PlayerEnergyType.AstralPower=>AstralPower,
        PlayerEnergyType.AbyssalEnergy=>AbyssalEnergy,
        _=>throw new ArgumentOutOfRangeException(nameof(energy))
    };

    public bool IsUnlocked(PlayerEnergyType energy) => energy switch
    {
        PlayerEnergyType.Aura or PlayerEnergyType.Mana or PlayerEnergyType.Prana=>true,
        PlayerEnergyType.NaturalEnergy=>NaturalEnergyUnlocked,
        PlayerEnergyType.AstralPower=>AstralPowerUnlocked,
        PlayerEnergyType.AbyssalEnergy=>AbyssalEnergyUnlocked,
        _=>throw new ArgumentOutOfRangeException(nameof(energy))
    };

    public Result<PlayerEnergyState> TrySpend(PlayerEnergyType energy,decimal amount)
    {
        if(amount<=0m)return Fail("energy.amount.invalid","An energy cost must be greater than zero.");
        if(!IsUnlocked(energy))return Fail("energy.locked","This higher-energy specialization has not been unlocked.");
        var pool=GetPool(energy);
        if(pool.Current<amount)return Fail("energy.insufficient","The player does not have enough current energy.");
        if(Revision==long.MaxValue)return Fail("energy.revision.exhausted","The player energy revision cannot be advanced further.");
        return Result<PlayerEnergyState>.Success(WithPool(energy,pool.WithCurrent(pool.Current-amount),Revision+1));
    }

    public Result<PlayerEnergyState> TryRestoreFromConsumable(PlayerEnergyType energy,decimal amount)
    {
        if(amount<=0m)return Fail("energy.amount.invalid","A consumable restoration must be greater than zero.");
        if(!IsUnlocked(energy))return Fail("energy.locked","This higher-energy specialization has not been unlocked.");
        var pool=GetPool(energy);
        if(amount>pool.Maximum-pool.Current)return Fail("energy.restore.exceeds_maximum","The restoration exceeds the pool's remaining capacity.");
        if(Revision==long.MaxValue)return Fail("energy.revision.exhausted","The player energy revision cannot be advanced further.");
        return Result<PlayerEnergyState>.Success(WithPool(energy,pool.WithCurrent(pool.Current+amount),Revision+1));
    }

    public Result<PlayerEnergyState> TryUnlock(PlayerEnergyType energy,decimal initialCurrent)
    {
        if(energy is PlayerEnergyType.Aura or PlayerEnergyType.Mana or PlayerEnergyType.Prana)
            return Fail("energy.already_basic","Aura, Mana and Prana are available from character creation.");
        if(IsUnlocked(energy))return Fail("energy.already_unlocked","This higher-energy specialization is already unlocked.");
        var pool=GetPool(energy);
        if(initialCurrent<0m||initialCurrent>pool.Maximum)return Fail("energy.unlock.value_out_of_range","The initial unlocked energy must be within its configured maximum.");
        if(Revision==long.MaxValue)return Fail("energy.revision.exhausted","The player energy revision cannot be advanced further.");
        return Result<PlayerEnergyState>.Success(WithPool(energy,pool.WithCurrent(initialCurrent),Revision+1,unlocked:true));
    }

    public Result<PlayerEnergyState> TryRestoreAtRest()
    {
        if(Revision==long.MaxValue)return Fail("energy.revision.exhausted","The player energy revision cannot be advanced further.");
        var changed= Aura.Current<Aura.Maximum || Mana.Current<Mana.Maximum || Prana.Current<Prana.Maximum ||
            (NaturalEnergyUnlocked&&NaturalEnergy.Current<NaturalEnergy.Maximum) ||
            (AstralPowerUnlocked&&AstralPower.Current<AstralPower.Maximum) ||
            (AbyssalEnergyUnlocked&&AbyssalEnergy.Current<AbyssalEnergy.Maximum);
        if(!changed)return Result<PlayerEnergyState>.Success(this);
        return Result<PlayerEnergyState>.Success(new PlayerEnergyState(PlayerId,Revision+1,
            Aura.WithCurrent(Aura.Maximum),Mana.WithCurrent(Mana.Maximum),Prana.WithCurrent(Prana.Maximum),
            NaturalEnergyUnlocked?NaturalEnergy.WithCurrent(NaturalEnergy.Maximum):NaturalEnergy,NaturalEnergyUnlocked,
            AstralPowerUnlocked?AstralPower.WithCurrent(AstralPower.Maximum):AstralPower,AstralPowerUnlocked,
            AbyssalEnergyUnlocked?AbyssalEnergy.WithCurrent(AbyssalEnergy.Maximum):AbyssalEnergy,AbyssalEnergyUnlocked));
    }

    /// <summary>Rebuilds maxima after attribute changes; the caller supplies all six current values explicitly.</summary>
    public Result<PlayerEnergyState> TryReconfigure(ResourceStatisticsContract stats,IReadOnlyDictionary<PlayerEnergyType,decimal> currentValues)
    {
        ArgumentNullException.ThrowIfNull(stats); ArgumentNullException.ThrowIfNull(currentValues);
        if(Revision==long.MaxValue)return Fail("energy.revision.exhausted","The player energy revision cannot be advanced further.");
        var maxima=new Dictionary<PlayerEnergyType,decimal>
        {
            [PlayerEnergyType.Aura]=stats.MaximumAura.Value,[PlayerEnergyType.Mana]=stats.MaximumMana.Value,
            [PlayerEnergyType.Prana]=stats.MaximumPrana.Value,[PlayerEnergyType.NaturalEnergy]=stats.MaximumNaturalEnergy.Value,
            [PlayerEnergyType.AstralPower]=stats.MaximumAstralPower.Value,[PlayerEnergyType.AbyssalEnergy]=stats.MaximumAbyssalEnergy.Value
        };
        if(currentValues.Count!=6||maxima.Keys.Any(key=>!currentValues.ContainsKey(key)))
            return Fail("energy.reconfigure.incomplete_values","A reconfiguration must supply a current value for all six energy types.");
        foreach(var (energy,maximum) in maxima)
        {
            var current=currentValues[energy];
            if(current<0m||current>maximum)return Fail("energy.reconfigure.value_out_of_range",$"The current value for '{energy}' is outside its new maximum.");
            if(!IsUnlocked(energy)&&current!=0m)return Fail("energy.reconfigure.locked_value_nonzero",$"Locked energy '{energy}' must remain at zero.");
        }
        return Result<PlayerEnergyState>.Success(new PlayerEnergyState(PlayerId,Revision+1,
            Rebuild(Aura,PlayerEnergyType.Aura,currentValues,maxima),Rebuild(Mana,PlayerEnergyType.Mana,currentValues,maxima),
            Rebuild(Prana,PlayerEnergyType.Prana,currentValues,maxima),Rebuild(NaturalEnergy,PlayerEnergyType.NaturalEnergy,currentValues,maxima),NaturalEnergyUnlocked,
            Rebuild(AstralPower,PlayerEnergyType.AstralPower,currentValues,maxima),AstralPowerUnlocked,
            Rebuild(AbyssalEnergy,PlayerEnergyType.AbyssalEnergy,currentValues,maxima),AbyssalEnergyUnlocked));
    }

    private PlayerEnergyState WithPool(PlayerEnergyType energy,ResourcePool pool,long revision,bool unlocked=false)=>energy switch
    {
        PlayerEnergyType.Aura=>new(PlayerId,revision,pool,Mana,Prana,NaturalEnergy,NaturalEnergyUnlocked,AstralPower,AstralPowerUnlocked,AbyssalEnergy,AbyssalEnergyUnlocked),
        PlayerEnergyType.Mana=>new(PlayerId,revision,Aura,pool,Prana,NaturalEnergy,NaturalEnergyUnlocked,AstralPower,AstralPowerUnlocked,AbyssalEnergy,AbyssalEnergyUnlocked),
        PlayerEnergyType.Prana=>new(PlayerId,revision,Aura,Mana,pool,NaturalEnergy,NaturalEnergyUnlocked,AstralPower,AstralPowerUnlocked,AbyssalEnergy,AbyssalEnergyUnlocked),
        PlayerEnergyType.NaturalEnergy=>new(PlayerId,revision,Aura,Mana,Prana,pool,NaturalEnergyUnlocked||unlocked,AstralPower,AstralPowerUnlocked,AbyssalEnergy,AbyssalEnergyUnlocked),
        PlayerEnergyType.AstralPower=>new(PlayerId,revision,Aura,Mana,Prana,NaturalEnergy,NaturalEnergyUnlocked,pool,AstralPowerUnlocked||unlocked,AbyssalEnergy,AbyssalEnergyUnlocked),
        PlayerEnergyType.AbyssalEnergy=>new(PlayerId,revision,Aura,Mana,Prana,NaturalEnergy,NaturalEnergyUnlocked,AstralPower,AstralPowerUnlocked,pool,AbyssalEnergyUnlocked||unlocked),
        _=>throw new ArgumentOutOfRangeException(nameof(energy))
    };

    private static ResourcePool Rebuild(ResourcePool old,PlayerEnergyType energy,IReadOnlyDictionary<PlayerEnergyType,decimal> currents,IReadOnlyDictionary<PlayerEnergyType,decimal> maxima)=>
        new(old.Id,currents[energy],maxima[energy]);
    private static ResourceId ResourceIdFor(EntityId id,PlayerEnergyType energy) =>
        new($"player-{id}-energy-{energy.ToString().ToLowerInvariant()}");
    private static ResourcePool Pool(EntityId id,PlayerEnergyType energy,decimal current,decimal maximum) =>
        new(ResourceIdFor(id,energy),current,maximum);
    private static Result<PlayerEnergyState> Fail(string code,string message)=>Result<PlayerEnergyState>.Failure(new GameError(code,message));
}
