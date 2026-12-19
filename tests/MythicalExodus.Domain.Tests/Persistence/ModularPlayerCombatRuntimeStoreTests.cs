using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Economy;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Headless.Combat;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class ModularPlayerCombatRuntimeStoreTests
{
    [Fact]
    public async Task SafeSaveCapturesPlayerSurvivalButNeverEnemyTemporalState_AndRuntimeReattachesIt()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-combat";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var initial = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var changed = new CombatantResourceState(
            initial.Vitality.TrySetCurrentBarValue(initial.Vitality.CurrentBar!.Current / 2m).Value,
            initial.TrySetPostureValue(37m).Value.Posture);
        var playerState = new CombatTemporalState(
            player.Id, changed, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero);
        var enemyId = EntityId.New();
        var enemyResources = new CombatantResourceState(
            new VitalityTrack([new ResourcePool(new ResourceId("enemy-vitality"), 50m, 100m)]),
            new ResourcePool(new ResourceId("enemy-posture"), 20m, 100m));
        var enemyState = new CombatTemporalState(
            enemyId, enemyResources, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero);

        using (var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority))
        {
            store.Save(player);
            store.Register(playerState);
            store.Register(enemyState);
            store.SaveAtRest();
        }

        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        Assert.Single(snapshot.CombatSurvivalStates);
        Assert.Equal(player.Id, snapshot.CombatSurvivalStates[0].PlayerId);
        AssertResourcesEqual(changed, snapshot.CombatSurvivalStates[0].Resources);

        using var runtime = new HeadlessCombatRuntime(directory.Path, slot, 60m, authority);
        runtime.RegisterCombatant(definition);
        var restored = Assert.Single(runtime.ActiveCombatants);
        AssertResourcesEqual(changed, restored.Resources);
        Assert.DoesNotContain(enemyId, runtime.AllCombatants.Select(state => state.EntityId));
    }

    [Fact]
    public void InterruptedEncounterDoesNotPublishVolatilePlayerSurvivalChanges()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-interrupted";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var safe = new CombatantResourceState(
            resources.Vitality.TrySetCurrentBarValue(resources.Vitality.CurrentBar!.Current / 2m).Value,
            resources.Posture);
        var interrupted = new CombatantResourceState(
            safe.Vitality,
            safe.TrySetPostureValue(safe.Posture.Maximum / 2m).Value.Posture);

        using (var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority))
        {
            store.Save(player);
            store.Register(new CombatTemporalState(
                player.Id, safe, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero));
            store.SaveAtRest();
            store.BeginCombat();
            Assert.True(store.TryGet(player.Id, out var current));
            var updated = new CombatTemporalState(
                player.Id, interrupted, contracts.Resources, current!.ImpactDebt,
                current.DebtCapacity, current.DebtDecayTimeSeconds,
                current.LastProcessedAt, current.PressureReceivedSinceLastUpdate,
                current.Revision + 1);
            Assert.True(store.TryCommit(current, updated));
        }

        using var restarted = new HeadlessCombatRuntime(directory.Path, slot, 60m, authority);
        restarted.RegisterCombatant(definition);
        var restored = Assert.Single(restarted.ActiveCombatants);
        AssertResourcesEqual(safe, restored.Resources);
        Assert.NotEqual(interrupted.Posture.Current, restored.Resources.Posture.Current);
    }

    [Fact]
    public async Task ResolvedCombatCommitsFinalPlayerSurvivalInTheSamePlayerSnapshot()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-complete";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var initial = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var finalResources = new CombatantResourceState(
            initial.Vitality.TrySetCurrentBarValue(initial.Vitality.CurrentBar!.Current / 3m).Value,
            initial.TrySetPostureValue(82m).Value.Posture);

        using (var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority))
        {
            store.Save(player);
            store.Register(new CombatTemporalState(
                player.Id, initial, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero));
            store.SaveAtRest();
            store.BeginCombat();
            Assert.True(store.TryGet(player.Id, out var current));
            var updated = new CombatTemporalState(
                player.Id, finalResources, contracts.Resources, current!.ImpactDebt,
                current.DebtCapacity, current.DebtDecayTimeSeconds,
                current.LastProcessedAt, current.PressureReceivedSinceLastUpdate,
                current.Revision + 1);
            Assert.True(store.TryCommit(current, updated));
            store.CompleteCombat();
        }

        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        AssertResourcesEqual(finalResources, Assert.Single(snapshot.CombatSurvivalStates).Resources);
        Assert.Equal(2, snapshot.Revision);
    }

    [Fact]
    public void RuntimeCreditsOnlyHostAuthorizedSoulRewardsAndRejectsReceiptReplay()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-soul-reward-runtime";
        var saveAuthority = new AllowSaveAuthority();
        var player = CreatePlayer();
        using (var bootstrap = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, saveAuthority))
        {
            bootstrap.Save(player);
            bootstrap.SaveWallet(SoulWallet.Create(player.Id, 400));
            bootstrap.SaveAtRest();
        }

        var rewardAuthority = new AllowRewardAuthority();
        var receipt = new SoulRewardReceipt(Guid.NewGuid(), player.Id, SoulRewardSource.Combat, 125);
        using (var runtime = new HeadlessCombatRuntime(
            directory.Path, slot, 60m, saveAuthority, soulRewardAuthority: rewardAuthority))
        {
            var result = runtime.CreditSoulReward(receipt);
            Assert.True(result.IsSuccess);
            Assert.Equal(525L, result.Value.Balance);
        }

        using var restarted = new HeadlessCombatRuntime(
            directory.Path, slot, 60m, saveAuthority, soulRewardAuthority: rewardAuthority);
        var replay = restarted.CreditSoulReward(receipt);
        Assert.True(replay.IsFailure);
        Assert.Equal("souls.reward.conflict", replay.Error!.Code);
        Assert.Equal(525L, restarted.SoulWallets.LoadWallet(player.Id)!.Balance);
    }

    [Fact]
    public async Task ModularWorldSafetyFactoryBindsAuthorityToThePlayerSaveLifecycle()
    {
        using var directory = new TemporaryDirectory();
        var player = CreatePlayer();
        var world = new SafeWorldState();
        using var runtime = HeadlessCombatRuntime.CreateModularWithWorldSafety(
            directory.Path, "modular-world-safety", 60m, world);
        runtime.PlayerCharacters.Save(player);

        runtime.SaveAtRest();
        runtime.BeginCombat();
        runtime.CompleteCombat();

        var snapshot = await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path))
            .LoadAsync(new SaveSlotId("modular-world-safety"));
        Assert.NotNull(snapshot);
        Assert.Equal(2, snapshot.Revision);
    }

    [Fact]
    public void RuntimeRestartRestoresAllFourPlayerDomainsFromOneResolvedSnapshot()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-four-domains";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var initial = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var finalResources = new CombatantResourceState(
            initial.Vitality.TrySetCurrentBarValue(initial.Vitality.CurrentBar!.Current / 2m).Value,
            initial.TrySetPostureValue(41m).Value.Posture);
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 875);
        var energy = PlayerEnergyState.Create(player.Id, contracts.Resources);

        using (var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority))
        {
            store.Save(player);
            store.SaveWallet(wallet);
            store.SaveEnergyState(energy);
            store.Register(new CombatTemporalState(
                player.Id, initial, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero));
            store.SaveAtRest();
            store.BeginCombat();
            Assert.True(store.TryGet(player.Id, out var current));
            Assert.True(store.TryCommit(current!, new CombatTemporalState(
                player.Id, finalResources, contracts.Resources, current!.ImpactDebt,
                current.DebtCapacity, current.DebtDecayTimeSeconds, current.LastProcessedAt,
                current.PressureReceivedSinceLastUpdate, current.Revision + 1)));
            store.SaveWallet(wallet.TryCredit(125).Value);
            store.CompleteCombat();
        }

        using var restarted = new HeadlessCombatRuntime(directory.Path, slot, 60m, authority);
        var restoredCharacter = restarted.PlayerCharacters.Load(player.Id);
        Assert.NotNull(restoredCharacter);
        Assert.Equal(player.Attributes, restoredCharacter!.Attributes);
        Assert.Equal(1000, restarted.SoulWallets.LoadWallet(player.Id)!.Balance);
        var restoredEnergy = restarted.PlayerEnergies.LoadEnergyState(player.Id);
        Assert.NotNull(restoredEnergy);
        Assert.Equal(energy.Aura.Maximum, restoredEnergy!.Aura.Maximum);
        Assert.Equal(energy.Mana.Maximum, restoredEnergy.Mana.Maximum);
        restarted.RegisterCombatant(definition);
        AssertResourcesEqual(finalResources, Assert.Single(restarted.ActiveCombatants).Resources);
    }

    [Fact]
    public async Task DeletingPlayerCascadesWalletEnergyAndSurvivalInOneSnapshot()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-player-delete-cascade";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 250);
        var energy = PlayerEnergyState.Create(player.Id, contracts.Resources);

        using var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        store.Save(player);
        store.SaveWallet(wallet);
        store.SaveEnergyState(energy);
        store.SaveCombatSurvivalState(new PlayerCombatSurvivalState(player.Id, resources));
        store.SaveAtRest();

        Assert.True(store.Delete(player.Id));
        Assert.Null(store.Load(player.Id));
        Assert.Null(store.LoadWallet(player.Id));
        Assert.Null(store.LoadEnergyState(player.Id));
        Assert.Null(store.LoadCombatSurvivalState(player.Id));
        store.SaveAtRest();

        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        Assert.Equal(2, snapshot.Revision);
        Assert.Empty(snapshot.Characters);
        Assert.Empty(snapshot.SoulWallets);
        Assert.Empty(snapshot.EnergyStates);
        Assert.Empty(snapshot.CombatSurvivalStates);
    }

    [Fact]
    public void DeletingRegisteredCombatantIsRejectedAndPreservesPlayerDomains()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-player-delete-registered";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 250);

        using var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        store.Save(player);
        store.SaveWallet(wallet);
        store.Register(new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero));
        store.SaveAtRest();

        Assert.False(store.Delete(player.Id));
        Assert.NotNull(store.Load(player.Id));
        Assert.Equal(wallet, store.LoadWallet(player.Id));
    }

    [Fact]
    public async Task PlayerRepositoryMutationCannotInterleaveWithRestSnapshot()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-rest-serialization";
        using var authority = new BlockingSaveAuthority();
        var player = CreatePlayer();
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 500);
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);

        using var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        store.Save(player);
        store.SaveWallet(wallet);
        store.Register(new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero));
        store.SaveAtRest();

        authority.BlockRestSave = true;
        var restSave = Task.Run(store.SaveAtRest);
        Assert.True(authority.RestSaveEntered.Wait(TimeSpan.FromSeconds(5)));

        using var mutationStarted = new ManualResetEventSlim();
        var updatedWallet = wallet.TryCredit(25).Value;
        var walletMutation = Task.Run(() =>
        {
            mutationStarted.Set();
            store.SaveWallet(updatedWallet);
        });

        try
        {
            Assert.True(mutationStarted.Wait(TimeSpan.FromSeconds(5)));
            Assert.False(walletMutation.IsCompleted);
        }
        finally
        {
            authority.ReleaseRestSave.Set();
        }

        await restSave.WaitAsync(TimeSpan.FromSeconds(5));
        await walletMutation.WaitAsync(TimeSpan.FromSeconds(5));

        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        Assert.Equal(wallet, Assert.Single(snapshot.SoulWallets));
        Assert.Equal(updatedWallet, store.LoadWallet(player.Id));
        Assert.Equal(2, snapshot.Revision);
    }

    [Fact]
    public async Task ProgressionCannotRefillEnergyOrUnlockSpecializations()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-progression-energy-invariants";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var state = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero);
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 500);
        var energy = PlayerEnergyState.Create(player.Id, contracts.Resources);

        using var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        store.Save(player);
        store.SaveWallet(wallet);
        store.SaveEnergyState(energy);
        store.Register(state);
        store.SaveAtRest();

        var updatedCharacter = PlayerCharacter.Restore(
            player.Id, player.Class, player.InitialAttributes,
            player.Attributes.Increase(CharacterAttribute.Strength));
        var debitedWallet = wallet.TryDebit(10).Value;
        var updatedCombatant = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m,
            SimulationInstant.Zero, revision: state.Revision + 1);

        var refilledEnergy = PlayerEnergyState.Restore(
            player.Id, energy.Revision + 1,
            new ResourcePool(energy.Aura.Id, energy.Aura.Current - 1m, energy.Aura.Maximum),
            energy.Mana, energy.Prana, energy.NaturalEnergy, energy.NaturalEnergyUnlocked,
            energy.AstralPower, energy.AstralPowerUnlocked,
            energy.AbyssalEnergy, energy.AbyssalEnergyUnlocked);
        var unlockedEnergy = PlayerEnergyState.Restore(
            player.Id, energy.Revision + 1,
            energy.Aura, energy.Mana, energy.Prana,
            energy.NaturalEnergy, true,
            energy.AstralPower, energy.AstralPowerUnlocked,
            energy.AbyssalEnergy, energy.AbyssalEnergyUnlocked);

        Assert.Throws<ArgumentException>(() => store.TryCommitPlayerProgression(
            player, updatedCharacter, wallet, debitedWallet, state, updatedCombatant,
            energy, refilledEnergy));
        Assert.Throws<ArgumentException>(() => store.TryCommitPlayerProgression(
            player, updatedCharacter, wallet, debitedWallet, state, updatedCombatant,
            energy, unlockedEnergy));

        Assert.True(store.TryGet(player.Id, out var current));
        Assert.Equal(state, current);
        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        Assert.Equal(1, snapshot.Revision);
        Assert.Equal(player.Attributes, Assert.Single(snapshot.Characters).Attributes);
        Assert.Equal(wallet, Assert.Single(snapshot.SoulWallets));
        Assert.Equal(energy, Assert.Single(snapshot.EnergyStates));
    }

    [Fact]
    public async Task ProgressionRejectsStaleTemporalSnapshotWithoutChangingDurableOrTemporalState()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-progression-stale-temporal";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var state = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero);
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 500);

        using var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        store.Save(player);
        store.SaveWallet(wallet);
        store.Register(state);
        store.SaveAtRest();

        var staleExpected = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0.25m, 100m, 2m, SimulationInstant.Zero);
        var updatedCharacter = PlayerCharacter.Restore(
            player.Id, player.Class, player.InitialAttributes,
            player.Attributes.Increase(CharacterAttribute.Strength));
        var debitedWallet = wallet.TryDebit(10).Value;
        var proposed = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m,
            SimulationInstant.Zero, revision: state.Revision + 1);

        Assert.False(store.TryCommitPlayerProgression(
            player, updatedCharacter, wallet, debitedWallet, staleExpected, proposed));

        Assert.True(store.TryGet(player.Id, out var current));
        Assert.Equal(state, current);
        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        Assert.Equal(1, snapshot.Revision);
        Assert.Equal(player.Attributes, Assert.Single(snapshot.Characters).Attributes);
        Assert.Equal(wallet, Assert.Single(snapshot.SoulWallets));
    }

    [Fact]
    public async Task ProgressionDeniedByRestSafetyDoesNotChangeDurableOrTemporalState()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-progression-denied";
        var authority = new ToggleSaveAuthority();
        var player = CreatePlayer();
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var state = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero);
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 500);

        using var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        store.Save(player);
        store.SaveWallet(wallet);
        store.Register(state);
        store.SaveAtRest();
        authority.AllowRestSave = false;

        var updatedCharacter = PlayerCharacter.Restore(
            player.Id, player.Class, player.InitialAttributes,
            player.Attributes.Increase(CharacterAttribute.Strength));
        var debitedWallet = wallet.TryDebit(10).Value;
        var proposed = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m,
            SimulationInstant.Zero, revision: state.Revision + 1);
        Assert.False(store.TryCommitPlayerProgression(
            player, updatedCharacter, wallet, debitedWallet, state, proposed));

        Assert.True(store.TryGet(player.Id, out var current));
        Assert.Equal(state, current);
        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        Assert.Equal(1, snapshot.Revision);
        Assert.Equal(player.Attributes, Assert.Single(snapshot.Characters).Attributes);
        Assert.Equal(wallet, Assert.Single(snapshot.SoulWallets));
    }

    [Fact]
    public async Task ProgressionRejectsSameIdentityCharacterWithStaleAttributeSnapshot()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-progression-stale-character";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var state = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero);
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 500);

        using var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        store.Save(player);
        store.SaveWallet(wallet);
        store.Register(state);
        store.SaveAtRest();

        var staleCharacter = PlayerCharacter.Restore(
            player.Id, player.Class, player.InitialAttributes,
            player.Attributes.Increase(CharacterAttribute.Strength));
        var updatedStaleCharacter = PlayerCharacter.Restore(
            player.Id, player.Class, player.InitialAttributes,
            staleCharacter.Attributes.Increase(CharacterAttribute.Agility));
        var debitedWallet = wallet.TryDebit(10).Value;
        var proposedCombatant = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m,
            SimulationInstant.Zero, revision: state.Revision + 1);

        Assert.False(store.TryCommitPlayerProgression(
            staleCharacter, updatedStaleCharacter, wallet, debitedWallet, state, proposedCombatant));

        Assert.True(store.TryGet(player.Id, out var current));
        Assert.Equal(state, current);
        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        Assert.Equal(1, snapshot.Revision);
        Assert.Equal(player.Attributes, Assert.Single(snapshot.Characters).Attributes);
        Assert.Equal(wallet, Assert.Single(snapshot.SoulWallets));
    }

    [Fact]
    public async Task ProgressionRejectsClassChangesAndSoulCreditsAsLevelUpTransitions()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-progression-transition-invariants";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var state = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero);
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 500);

        using var store = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        store.Save(player);
        store.SaveWallet(wallet);
        store.Register(state);
        store.SaveAtRest();

        var validUpdatedCharacter = PlayerCharacter.Restore(
            player.Id, player.Class, player.InitialAttributes,
            player.Attributes.Increase(CharacterAttribute.Strength));
        var classChangedCharacter = PlayerCharacter.Restore(
            player.Id, PlayerClass.Reaper, player.InitialAttributes,
            player.Attributes.Increase(CharacterAttribute.Strength));
        var debitedWallet = wallet.TryDebit(10).Value;
        var creditedWallet = wallet.TryCredit(10).Value;
        var updatedCombatant = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m,
            SimulationInstant.Zero, revision: state.Revision + 1);

        Assert.Throws<ArgumentException>(() => store.TryCommitPlayerProgression(
            player, classChangedCharacter, wallet, debitedWallet, state, updatedCombatant));
        Assert.Throws<ArgumentException>(() => store.TryCommitPlayerProgression(
            player, validUpdatedCharacter, wallet, creditedWallet, state, updatedCombatant));

        Assert.True(store.TryGet(player.Id, out var current));
        Assert.Equal(state, current);
        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        Assert.Equal(1, snapshot.Revision);
        Assert.Equal(player, Assert.Single(snapshot.Characters));
        Assert.Equal(wallet, Assert.Single(snapshot.SoulWallets));
    }

    [Fact]
    public async Task ProgressionCasConflictLeavesStaleRuntimeTemporalStateUnchanged()
    {
        using var directory = new TemporaryDirectory();
        const string slot = "modular-progression-cas-conflict";
        var authority = new AllowSaveAuthority();
        var player = CreatePlayer();
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var resources = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var state = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m, SimulationInstant.Zero);
        var wallet = MythicalExodus.Domain.Economy.SoulWallet.Create(player.Id, 500);

        using (var seed = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority))
        {
            seed.Save(player);
            seed.SaveWallet(wallet);
            seed.Register(state);
            seed.SaveAtRest();
        }

        using var first = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        using var stale = ModularPlayerSaveRuntimeFactory.Open(directory.Path, slot, authority);
        first.Register(state);
        stale.Register(state);
        var updatedPlayer = PlayerCharacter.Restore(
            player.Id, player.Class, player.InitialAttributes,
            player.Attributes.Increase(CharacterAttribute.Strength));
        var debited = wallet.TryDebit(10).Value;
        var proposed = new CombatTemporalState(
            player.Id, resources, contracts.Resources, 0m, 100m, 2m,
            SimulationInstant.Zero, revision: state.Revision + 1);

        Assert.True(first.TryCommitPlayerProgression(
            player, updatedPlayer, wallet, debited, state, proposed));
        Assert.False(stale.TryCommitPlayerProgression(
            player, updatedPlayer, wallet, debited, state, proposed));

        Assert.True(stale.TryGet(player.Id, out var staleCurrent));
        Assert.Equal(state, staleCurrent);
        var snapshot = (await new PlayerSaveSnapshotLoader(
            new JsonFileSaveTransactionStore(directory.Path)).LoadAsync(new SaveSlotId(slot)))!;
        Assert.Equal(2, snapshot.Revision);
        Assert.Equal(debited, Assert.Single(snapshot.SoulWallets));
    }

    private static void AssertResourcesEqual(CombatantResourceState expected, CombatantResourceState actual)
    {
        Assert.Equal(
            expected.Vitality.Bars.Select(bar => (bar.Id.Value, bar.Current, bar.Maximum)),
            actual.Vitality.Bars.Select(bar => (bar.Id.Value, bar.Current, bar.Maximum)));
        Assert.Equal(expected.Posture.Id.Value, actual.Posture.Id.Value);
        Assert.Equal(expected.Posture.Current, actual.Posture.Current);
        Assert.Equal(expected.Posture.Maximum, actual.Posture.Maximum);
    }

    private static PlayerCharacter CreatePlayer() =>
        new(EntityId.New(), PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));

    private sealed class SafeWorldState : MythicalExodus.Headless.Persistence.IHeadlessPlayerSaveSafetyState
    {
        public bool IsEncounterResolved => true;
        public bool IsPlayerAtSafeRestPoint => true;
        public bool HasPendingWorldMutations => false;
        public string? UnsafeReason => null;
    }

    private sealed class ToggleSaveAuthority : IPlayerSaveSafetyAuthority
    {
        public bool AllowRestSave { get; set; } = true;
        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() => PlayerSaveAuthorizationDecision.Authorized();
        public PlayerSaveAuthorizationDecision EvaluateRestSave() => AllowRestSave
            ? PlayerSaveAuthorizationDecision.Authorized()
            : PlayerSaveAuthorizationDecision.Rejected("The test host denied the rest save.");
    }

    private sealed class BlockingSaveAuthority : IPlayerSaveSafetyAuthority, IDisposable
    {
        public bool BlockRestSave { get; set; }
        public ManualResetEventSlim RestSaveEntered { get; } = new();
        public ManualResetEventSlim ReleaseRestSave { get; } = new();

        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() =>
            PlayerSaveAuthorizationDecision.Authorized();

        public PlayerSaveAuthorizationDecision EvaluateRestSave()
        {
            if (BlockRestSave)
            {
                RestSaveEntered.Set();
                if (!ReleaseRestSave.Wait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("The test did not release the blocked rest-save authorization.");
            }
            return PlayerSaveAuthorizationDecision.Authorized();
        }

        public void Dispose()
        {
            RestSaveEntered.Dispose();
            ReleaseRestSave.Dispose();
        }
    }

    private sealed class AllowRewardAuthority : ISoulRewardAuthority
    {
        public SoulRewardAuthorizationDecision Evaluate(SoulRewardReceipt receipt) =>
            SoulRewardAuthorizationDecision.Authorized(receipt.RewardEventId);
    }

    private sealed class AllowSaveAuthority : IPlayerSaveSafetyAuthority
    {
        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() => PlayerSaveAuthorizationDecision.Authorized();
        public PlayerSaveAuthorizationDecision EvaluateRestSave() => PlayerSaveAuthorizationDecision.Authorized();
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }
        public string Path { get; }
        public void Dispose()
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
        }
    }
}
