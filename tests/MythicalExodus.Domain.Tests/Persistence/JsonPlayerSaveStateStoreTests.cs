using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Characters;
using MythicalExodus.Application.Economy;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class JsonPlayerSaveStateStoreTests
{
    [Fact]
    public void PlayerCreationPersistsCharacterWalletAndDerivedEnergyAsOneSnapshot()
    {
        var durable = new InMemorySaveTransactionStore();
        var slot = new SaveSlotId("slot-player-creation");
        var store = new JsonPlayerSaveStateStore(durable, slot, new AllowPlayerSaveAuthority());
        var playerId = EntityId.New();
        var service = new PlayerCharacterCreationService(store);

        var created = service.Create(playerId, PlayerClass.Warrior, initialSoulBalance: 125);

        Assert.True(created.IsSuccess);
        Assert.Equal(playerId, created.Value.Character.Id);
        Assert.Equal(1, created.Value.Character.Level);
        Assert.Equal(125L, created.Value.SoulWallet.Balance);
        Assert.Equal(0L, created.Value.EnergyState.Revision);
        Assert.Equal(created.Value.EnergyState.Aura.Maximum, created.Value.EnergyState.Aura.Current);
        Assert.Equal(created.Value.EnergyState.Mana.Maximum, created.Value.EnergyState.Mana.Current);
        Assert.Equal(created.Value.EnergyState.Prana.Maximum, created.Value.EnergyState.Prana.Current);
        Assert.False(created.Value.EnergyState.NaturalEnergyUnlocked);
        Assert.False(created.Value.EnergyState.AstralPowerUnlocked);
        Assert.False(created.Value.EnergyState.AbyssalEnergyUnlocked);
        Assert.NotNull(durable.Snapshot);
        Assert.Equal(1L, durable.Snapshot!.Revision);

        var restored = new JsonPlayerSaveStateStore(durable, slot, new AllowPlayerSaveAuthority());
        Assert.NotNull(restored.Load(playerId));
        Assert.Equal(125L, restored.LoadWallet(playerId)!.Balance);
        Assert.Equal(created.Value.EnergyState, restored.LoadEnergyState(playerId));
    }

    [Fact]
    public void PlayerCreationRejectsStaleSaveSessionAndRollsBackAllInitialRecords()
    {
        var durable = new InMemorySaveTransactionStore();
        var slot = new SaveSlotId("slot-player-creation-stale");
        var authority = new AllowPlayerSaveAuthority();
        var current = new JsonPlayerSaveStateStore(durable, slot, authority);
        var stale = new JsonPlayerSaveStateStore(durable, slot, authority);
        var currentId = EntityId.New();
        var staleId = EntityId.New();

        var first = new PlayerCharacterCreationService(current)
            .Create(currentId, PlayerClass.Warrior, 0);
        var staleCreation = new PlayerCharacterCreationService(stale)
            .Create(staleId, PlayerClass.Reaper, 450);

        Assert.True(first.IsSuccess);
        Assert.True(staleCreation.IsFailure);
        Assert.Equal("character.creation.conflict", staleCreation.Error!.Code);
        Assert.Null(stale.Load(staleId));
        Assert.Null(stale.LoadWallet(staleId));
        Assert.Null(stale.LoadEnergyState(staleId));
        Assert.Equal(1L, durable.Snapshot!.Revision);
        var restored = new JsonPlayerSaveStateStore(durable, slot, authority);
        Assert.NotNull(restored.Load(currentId));
        Assert.Null(restored.Load(staleId));
    }

    [Fact]
    public void PlayerCreationStoreRejectsEnergyThatDoesNotMatchTheDerivedInitialProfile()
    {
        var durable = new InMemorySaveTransactionStore();
        var store = new JsonPlayerSaveStateStore(
            durable, new SaveSlotId("slot-player-creation-invalid-energy"), new AllowPlayerSaveAuthority());
        var playerId = EntityId.New();
        var attributes = PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior);
        var character = new PlayerCharacter(playerId, PlayerClass.Warrior, attributes);
        var resourceStatistics = new MythicalExodus.Domain.Statistics.DerivedStatisticsContractFactory()
            .Create(new MythicalExodus.Domain.Statistics.DerivedStatisticsCalculator().Calculate(attributes))
            .Resources;
        var initial = PlayerEnergyState.Create(playerId, resourceStatistics);
        var altered = PlayerEnergyState.Restore(
            playerId,
            0,
            initial.Aura.WithCurrent(initial.Aura.Current - 1m),
            initial.Mana,
            initial.Prana,
            initial.NaturalEnergy,
            initial.NaturalEnergyUnlocked,
            initial.AstralPower,
            initial.AstralPowerUnlocked,
            initial.AbyssalEnergy,
            initial.AbyssalEnergyUnlocked);

        Assert.Throws<ArgumentException>(() =>
            store.TryCreatePlayerAggregate(character, SoulWallet.Create(playerId), altered));
        Assert.Null(store.Load(playerId));
        Assert.Null(store.LoadWallet(playerId));
        Assert.Null(store.LoadEnergyState(playerId));
        Assert.Null(durable.Snapshot);
    }

    [Fact]
    public void PlayerCreationRejectsDuplicateIdentityWithoutChangingTheExistingAggregate()
    {
        var durable = new InMemorySaveTransactionStore();
        var slot = new SaveSlotId("slot-player-creation-duplicate");
        var store = new JsonPlayerSaveStateStore(durable, slot, new AllowPlayerSaveAuthority());
        var playerId = EntityId.New();
        var service = new PlayerCharacterCreationService(store);

        var first = service.Create(playerId, PlayerClass.Warrior, 0);
        var duplicate = service.Create(playerId, PlayerClass.Reaper, 500);

        Assert.True(first.IsSuccess);
        Assert.True(duplicate.IsFailure);
        Assert.Equal("character.creation.conflict", duplicate.Error!.Code);
        Assert.Equal(1L, durable.Snapshot!.Revision);
        Assert.Equal(PlayerClass.Warrior, store.Load(playerId)!.Class);
        Assert.Equal(0L, store.LoadWallet(playerId)!.Balance);
        Assert.Equal(first.Value.EnergyState, store.LoadEnergyState(playerId));
    }

    [Fact]
    public void PlayerMutationsRemainVolatileDuringCombatAndCommitTogetherAfterResolution()
    {
        var durable = new InMemorySaveTransactionStore();
        var authority = new AllowPlayerSaveAuthority();
        var slot = new SaveSlotId("slot-01");
        var store = new JsonPlayerSaveStateStore(durable, slot, authority);
        var id = EntityId.New();
        var character = new PlayerCharacter(id, PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
        var wallet = SoulWallet.Create(id, 1000);

        store.Save(character);
        store.SaveWallet(wallet);
        store.SaveCombatSurvivalState(new PlayerCombatSurvivalState(id,
            new CombatantResourceState(
                new VitalityTrack([new ResourcePool(new ResourceId("player-vitality"), 65m, 100m)]),
                new ResourcePool(new ResourceId("player-posture"), 15m, 100m)), 3));
        store.BeginCombat();
        Assert.Null(durable.Snapshot);

        store.SaveWallet(wallet.TryCredit(250).Value);
        Assert.Equal(1250, store.LoadWallet(id)!.Balance);
        Assert.Null(durable.Snapshot);

        store.CompleteCombat();

        Assert.NotNull(durable.Snapshot);
        Assert.Equal(5, durable.Snapshot!.Sections.Count);
        var restored = new JsonPlayerSaveStateStore(durable, slot, authority);
        Assert.Equal(1250, restored.LoadWallet(id)!.Balance);
        Assert.NotNull(restored.Load(id));
        var survival = restored.LoadCombatSurvivalState(id)!;
        Assert.Equal(65m, survival.Resources.Vitality.CurrentBar!.Current);
        Assert.Equal(15m, survival.Resources.Posture.Current);
        Assert.Equal(3, survival.Revision);
    }

    [Fact]
    public void SoulRewardCreditPersistsWalletAndReceiptAtomicallyAndRejectsReplayAfterRestart()
    {
        var durable = new InMemorySaveTransactionStore();
        var authority = new AllowPlayerSaveAuthority();
        var slot = new SaveSlotId("slot-soul-reward-replay");
        var store = new JsonPlayerSaveStateStore(durable, slot, authority);
        var playerId = EntityId.New();
        store.Save(new PlayerCharacter(playerId, PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior)));
        store.SaveWallet(SoulWallet.Create(playerId, 100));
        store.SaveAtRest();

        var rewardAuthority = new AllowSoulRewardAuthority();
        var service = new SoulRewardService(store, store, rewardAuthority);
        var receipt = new SoulRewardReceipt(Guid.NewGuid(), playerId, SoulRewardSource.Boss, 250);

        var credited = service.Credit(receipt);

        Assert.True(credited.IsSuccess);
        Assert.Equal(350L, credited.Value.Balance);
        Assert.Contains(PlayerSaveSectionCodec.SoulRewardReceiptsSectionId,
            durable.Snapshot!.Sections.Select(section => section.SectionId));

        var restored = new JsonPlayerSaveStateStore(durable, slot, authority);
        Assert.Equal(350L, restored.LoadWallet(playerId)!.Balance);
        Assert.Contains(restored.LoadAllSoulRewardReceipts(), item => item == receipt);

        var replay = new SoulRewardService(restored, restored, rewardAuthority).Credit(receipt);
        Assert.True(replay.IsFailure);
        Assert.Equal("souls.reward.conflict", replay.Error!.Code);
        Assert.Equal(350L, restored.LoadWallet(playerId)!.Balance);
        Assert.Single(restored.LoadAllSoulRewardReceipts());
    }

    [Fact]
    public void DifferentReceiptIdsCannotCreditTheSameCanonicalRewardEventTwice()
    {
        var durable = new InMemorySaveTransactionStore();
        var slot = new SaveSlotId("slot-soul-reward-event-id");
        var store = new JsonPlayerSaveStateStore(durable, slot, new AllowPlayerSaveAuthority());
        var playerId = EntityId.New();
        store.Save(new PlayerCharacter(playerId, PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior)));
        store.SaveWallet(SoulWallet.Create(playerId, 200));
        store.SaveAtRest();

        var canonicalEventId = Guid.NewGuid();
        var authority = new CanonicalRewardAuthority(canonicalEventId);
        var first = new SoulRewardReceipt(Guid.NewGuid(), playerId, SoulRewardSource.Boss, 80);
        var alternate = new SoulRewardReceipt(Guid.NewGuid(), playerId, SoulRewardSource.Boss, 80);
        var service = new SoulRewardService(store, store, authority);

        Assert.True(service.Credit(first).IsSuccess);
        var replayWithDifferentReceiptId = service.Credit(alternate);

        Assert.True(replayWithDifferentReceiptId.IsFailure);
        Assert.Equal("souls.reward.conflict", replayWithDifferentReceiptId.Error!.Code);
        Assert.Equal(280L, store.LoadWallet(playerId)!.Balance);
        var consumed = Assert.Single(store.LoadAllSoulRewardReceipts());
        Assert.Equal(first.ReceiptId, consumed.ReceiptId);
        Assert.Equal(canonicalEventId, consumed.RewardEventId);
    }

    [Fact]
    public void StaleSoulRewardSessionRollsBackWalletAndDoesNotConsumeReceipt()
    {
        var durable = new InMemorySaveTransactionStore();
        var saveAuthority = new AllowPlayerSaveAuthority();
        var slot = new SaveSlotId("slot-soul-reward-stale");
        var first = new JsonPlayerSaveStateStore(durable, slot, saveAuthority);
        var playerId = EntityId.New();
        first.Save(new PlayerCharacter(playerId, PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior)));
        first.SaveWallet(SoulWallet.Create(playerId, 100));
        first.SaveAtRest();

        var stale = new JsonPlayerSaveStateStore(durable, slot, saveAuthority);
        var rewardAuthority = new AllowSoulRewardAuthority();
        var firstReceipt = new SoulRewardReceipt(Guid.NewGuid(), playerId, SoulRewardSource.Combat, 50);
        var staleReceipt = new SoulRewardReceipt(Guid.NewGuid(), playerId, SoulRewardSource.Exploration, 75);
        Assert.True(new SoulRewardService(first, first, rewardAuthority).Credit(firstReceipt).IsSuccess);

        var staleResult = new SoulRewardService(stale, stale, rewardAuthority).Credit(staleReceipt);

        Assert.True(staleResult.IsFailure);
        Assert.Equal("souls.reward.conflict", staleResult.Error!.Code);
        Assert.Equal(100L, stale.LoadWallet(playerId)!.Balance);
        Assert.Empty(stale.LoadAllSoulRewardReceipts());
        var restored = new JsonPlayerSaveStateStore(durable, slot, saveAuthority);
        Assert.Equal(150L, restored.LoadWallet(playerId)!.Balance);
        Assert.Contains(restored.LoadAllSoulRewardReceipts(), receipt => receipt == firstReceipt);
        Assert.DoesNotContain(restored.LoadAllSoulRewardReceipts(), receipt => receipt == staleReceipt);
    }

    [Fact]
    public void UnauthorizedSoulRewardDoesNotChangeWalletOrConsumeReceipt()
    {
        var durable = new InMemorySaveTransactionStore();
        var slot = new SaveSlotId("slot-soul-reward-denied");
        var store = new JsonPlayerSaveStateStore(durable, slot, new AllowPlayerSaveAuthority());
        var playerId = EntityId.New();
        store.Save(new PlayerCharacter(playerId, PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior)));
        store.SaveWallet(SoulWallet.Create(playerId, 100));
        store.SaveAtRest();

        var receipt = new SoulRewardReceipt(Guid.NewGuid(), playerId, SoulRewardSource.Commerce, 75);
        var service = new SoulRewardService(store, store, new DenySoulRewardAuthority());

        var result = service.Credit(receipt);

        Assert.True(result.IsFailure);
        Assert.Equal("souls.reward.not_authorized", result.Error!.Code);
        Assert.Equal(100L, store.LoadWallet(playerId)!.Balance);
        Assert.Empty(store.LoadAllSoulRewardReceipts());
        Assert.Equal(1L, durable.Snapshot!.Revision);
    }

    [Fact]
    public void InterruptedCombatRestoresTheLastCommittedPlayerSurvivalSnapshot()
    {
        var durable = new InMemorySaveTransactionStore();
        var authority = new AllowPlayerSaveAuthority();
        var slot = new SaveSlotId("slot-interrupted-survival");
        var store = new JsonPlayerSaveStateStore(durable, slot, authority);
        var id = EntityId.New();
        store.Save(new PlayerCharacter(id, PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior)));
        store.SaveCombatSurvivalState(new PlayerCombatSurvivalState(id,
            new CombatantResourceState(
                new VitalityTrack([new ResourcePool(new ResourceId("vitality"), 80m, 100m)]),
                new ResourcePool(new ResourceId("posture"), 20m, 100m)), 1));
        store.SaveAtRest();

        store.BeginCombat();
        store.SaveCombatSurvivalState(new PlayerCombatSurvivalState(id,
            new CombatantResourceState(
                new VitalityTrack([new ResourcePool(new ResourceId("vitality"), 10m, 100m)]),
                new ResourcePool(new ResourceId("posture"), 95m, 100m)), 2));

        Assert.Throws<InvalidOperationException>(() => store.SaveAtRest());
        var afterInterruption = new JsonPlayerSaveStateStore(durable, slot, authority);
        var restored = afterInterruption.LoadCombatSurvivalState(id)!;
        Assert.Equal(80m, restored.Resources.Vitality.CurrentBar!.Current);
        Assert.Equal(20m, restored.Resources.Posture.Current);
        Assert.Equal(1, restored.Revision);
        Assert.Equal(1, durable.Snapshot!.Revision);
    }

    [Fact]
    public void StalePlayerSessionCannotOverwriteNewerSaveRevision()
    {
        var durable = new InMemorySaveTransactionStore();
        var authority = new AllowPlayerSaveAuthority();
        var slot = new SaveSlotId("slot-01");
        var first = new JsonPlayerSaveStateStore(durable, slot, authority);
        var stale = new JsonPlayerSaveStateStore(durable, slot, authority);
        var id = EntityId.New();
        var character = new PlayerCharacter(id, PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));

        stale.Save(character);
        first.Save(character);
        first.SaveAtRest();
        stale.SaveWallet(SoulWallet.Create(id, 500));

        Assert.Throws<InvalidOperationException>(() => stale.SaveAtRest());
        Assert.Equal(1, durable.Snapshot!.Revision);
        Assert.Empty(PlayerSaveSectionCodec.ReadSoulWallets(
            durable.Snapshot.Sections.Single(x => x.SectionId == PlayerSaveSectionCodec.SoulWalletSectionId)));
    }

    [Fact]
    public void SnapshotCommit_RejectsCombatSurvivalStateWithoutOwningCharacter()
    {
        var durable = new InMemorySaveTransactionStore();
        var store = new JsonPlayerSaveStateStore(
            durable, new SaveSlotId("slot-orphan-survival"), new AllowPlayerSaveAuthority());
        var id = EntityId.New();
        store.SaveCombatSurvivalState(new PlayerCombatSurvivalState(id,
            new CombatantResourceState(new VitalityTrack([]),
                new ResourcePool(new ResourceId("posture"), 0m, 100m))));

        Assert.Throws<InvalidDataException>(() => store.SaveAtRest());
        Assert.Null(durable.Snapshot);
    }

    [Fact]
    public void SnapshotCommit_RejectsWalletWithoutOwningCharacter()
    {
        var durable = new InMemorySaveTransactionStore();
        var store = new JsonPlayerSaveStateStore(
            durable, new SaveSlotId("slot-orphan"), new AllowPlayerSaveAuthority());
        store.SaveWallet(SoulWallet.Create(EntityId.New(), 100));

        Assert.Throws<InvalidDataException>(() => store.SaveAtRest());
        Assert.Null(durable.Snapshot);
    }

    private sealed class CanonicalRewardAuthority(Guid canonicalEventId) : ISoulRewardAuthority
    {
        public SoulRewardAuthorizationDecision Evaluate(SoulRewardReceipt receipt) =>
            SoulRewardAuthorizationDecision.Authorized(canonicalEventId);
    }

    private sealed class AllowSoulRewardAuthority : ISoulRewardAuthority
    {
        public SoulRewardAuthorizationDecision Evaluate(SoulRewardReceipt receipt) =>
            SoulRewardAuthorizationDecision.Authorized(receipt.RewardEventId);
    }

    private sealed class DenySoulRewardAuthority : ISoulRewardAuthority
    {
        public SoulRewardAuthorizationDecision Evaluate(SoulRewardReceipt receipt) =>
            SoulRewardAuthorizationDecision.Rejected("The host has no matching reward event.");
    }

    private sealed class AllowPlayerSaveAuthority : IPlayerSaveSafetyAuthority
    {
        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() => PlayerSaveAuthorizationDecision.Authorized();
        public PlayerSaveAuthorizationDecision EvaluateRestSave() => PlayerSaveAuthorizationDecision.Authorized();
    }

    private sealed class InMemorySaveTransactionStore : ISaveTransactionStore
    {
        public SaveSnapshot? Snapshot { get; private set; }

        public ValueTask<SaveSnapshot?> LoadAsync(SaveSlotId slotId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(Snapshot?.SlotId == slotId ? Snapshot : null);
        }

        public ValueTask<SaveTransactionResult> CommitAsync(SaveTransaction transaction, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var currentRevision = Snapshot?.Revision;
            if (transaction.ExpectedRevision != currentRevision)
                return ValueTask.FromResult(new SaveTransactionResult(SaveTransactionStatus.RevisionConflict, currentRevision));
            var revision = (currentRevision ?? 0) + 1;
            Snapshot = new SaveSnapshot(transaction.SlotId, transaction.GameId, transaction.SaveId,
                transaction.FormatVersion, revision, transaction.SavedAtUtc, transaction.Sections);
            return ValueTask.FromResult(new SaveTransactionResult(SaveTransactionStatus.Committed, revision));
        }
    }
}
