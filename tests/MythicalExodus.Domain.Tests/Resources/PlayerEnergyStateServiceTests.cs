using MythicalExodus.Application.Resources;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Domain.Tests.Resources;

public sealed class PlayerEnergyStateServiceTests
{
    [Fact]
    public void Spend_UsesRevisionCheckedRepositoryCommitAndSurvivesRestart()
    {
        var path = CreateSavePath();
        try
        {
            var playerId = EntityId.New();
            var stats = CreateStatistics();
            var store = new JsonCombatTemporalStateStore(path);
            store.SaveEnergyState(PlayerEnergyState.Create(playerId, stats));
            var service = new PlayerEnergyStateService(store);

            var spent = service.Spend(playerId, PlayerEnergyType.Aura, 10m);

            Assert.True(spent.IsSuccess);
            Assert.Equal(stats.MaximumAura.Value - 10m, spent.Value.Aura.Current);
            Assert.Equal(1, spent.Value.Revision);

            var restarted = new JsonCombatTemporalStateStore(path);
            Assert.Equal(spent.Value, restarted.LoadEnergyState(playerId));
        }
        finally
        {
            DeleteSave(path);
        }
    }

    [Fact]
    public void CommitTransition_RejectsStaleSnapshotWithoutPartialMutation()
    {
        var path = CreateSavePath();
        try
        {
            var playerId = EntityId.New();
            var store = new JsonCombatTemporalStateStore(path);
            var initial = PlayerEnergyState.Create(playerId, CreateStatistics());
            store.SaveEnergyState(initial);
            var service = new PlayerEnergyStateService(store);
            var updated = initial.TrySpend(PlayerEnergyType.Mana, 5m).Value;
            Assert.True(service.CommitTransition(initial, updated).IsSuccess);

            var stale = initial.TrySpend(PlayerEnergyType.Aura, 5m).Value;
            var result = service.CommitTransition(initial, stale);

            Assert.True(result.IsFailure);
            Assert.Equal("energy.revision_conflict", result.Error!.Code);
            Assert.Equal(updated, store.LoadEnergyState(playerId));
        }
        finally
        {
            DeleteSave(path);
        }
    }

    [Fact]
    public void RestAndSpecializationUnlockRequireExplicitAuthorization()
    {
        var path = CreateSavePath();
        try
        {
            var playerId = EntityId.New();
            var store = new JsonCombatTemporalStateStore(path);
            var initial = PlayerEnergyState.Create(playerId, CreateStatistics())
                .TrySpend(PlayerEnergyType.Aura, 10m).Value;
            store.SaveEnergyState(initial);
            var authority = new TestPlayerEnergyMutationAuthority();
            var service = new PlayerEnergyStateService(store, mutationAuthority: authority);

            Assert.Equal("energy.rest.not_authorized",
                service.RestoreAtRest(playerId).Error!.Code);
            Assert.Equal("energy.unlock.authorization_required",
                service.UnlockAfterSpecialization(playerId, PlayerEnergyType.NaturalEnergy, 5m).Error!.Code);

            authority.AllowSpecializationUnlock = true;
            var unlocked = service.UnlockAfterSpecialization(
                playerId, PlayerEnergyType.NaturalEnergy, 5m);
            Assert.True(unlocked.IsSuccess);
            Assert.True(unlocked.Value.NaturalEnergyUnlocked);
            Assert.Equal(5m, unlocked.Value.NaturalEnergy.Current);

            authority.AllowRestRestore = true;
            var rested = service.RestoreAtRest(playerId);
            Assert.True(rested.IsSuccess);
            Assert.Equal(rested.Value.Aura.Maximum, rested.Value.Aura.Current);
            Assert.Equal(rested.Value.NaturalEnergy.Maximum, rested.Value.NaturalEnergy.Current);
        }
        finally
        {
            DeleteSave(path);
        }
    }

    private sealed class TestPlayerEnergyMutationAuthority : IPlayerEnergyMutationAuthority
    {
        public bool AllowRestRestore { get; set; }
        public bool AllowSpecializationUnlock { get; set; }

        public PlayerEnergyMutationAuthorizationDecision EvaluateRestRestore(EntityId playerId) =>
            AllowRestRestore
                ? PlayerEnergyMutationAuthorizationDecision.Authorized()
                : PlayerEnergyMutationAuthorizationDecision.Rejected("Test host denied rest restoration.");

        public PlayerEnergyMutationAuthorizationDecision EvaluateSpecializationUnlock(
            EntityId playerId, PlayerEnergyType energy) =>
            AllowSpecializationUnlock
                ? PlayerEnergyMutationAuthorizationDecision.Authorized()
                : PlayerEnergyMutationAuthorizationDecision.Rejected("Test host denied specialization unlock.");
    }

    private static ResourceStatisticsContract CreateStatistics()
    {
        var attributes = PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior);
        return new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(attributes)).Resources;
    }

    private static string CreateSavePath()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"mythical-energy-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "save.json");
    }

    private static void DeleteSave(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
