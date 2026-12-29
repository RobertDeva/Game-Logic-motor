using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Resources;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Headless.Combat;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.Application.Statistics;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatantRegistrationServiceTests
{
    [Fact]
    public void Registers_player_from_authoritative_character_and_derived_statistics()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var definition = CombatantDefinition.ForPlayer(
                player,
                impactDebtCapacity: 100m,
                impactDebtDecayTimeSeconds: 2m);

            runtime.RegisterCombatant(definition);

            var context = runtime.CreateImpactContext(player.Id);
            Assert.True(context.IsSuccess);
            Assert.Equal(CombatantRole.Player, context.Value.Role);
            Assert.Equal(player.Attributes, context.Value.Attributes);
            Assert.Equal(0L, context.Value.StateRevision);
            Assert.Equal(context.Value.Resources.Vitality.CurrentBar!.Maximum,
                new DerivedStatisticsCalculator().Calculate(player.Attributes)[DerivedStatisticId.MaximumVitality].Value);
            Assert.Single(runtime.ActiveCombatants);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Registers_enemy_and_multi_bar_boss_using_content_vitality_profiles()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var attributes = new CharacterAttributes(30, 25, 20, 25, 15, 20, 20, 15);
            var enemy = new CombatantDefinition(
                EntityId.New(), CombatantRole.Enemy, attributes, 100m, 2m,
                vitalityBarMaximums: [1_200m],
                maximumPosture: 450m);
            var boss = new CombatantDefinition(
                EntityId.New(), CombatantRole.Enemy, attributes, 250m, 3m,
                vitalityBarMaximums: [8_000m, 8_000m, 8_000m],
                maximumPosture: 2_400m);

            runtime.RegisterCombatant(enemy);
            runtime.RegisterCombatant(boss);

            var enemyContext = runtime.CreateImpactContext(enemy.EntityId);
            var bossContext = runtime.CreateImpactContext(boss.EntityId);

            Assert.True(enemyContext.IsSuccess);
            Assert.True(bossContext.IsSuccess);
            Assert.Single(enemyContext.Value.Resources.Vitality.Bars);
            Assert.Equal(1_200m, enemyContext.Value.Resources.Vitality.CurrentBar!.Maximum);
            Assert.Collection(
                bossContext.Value.Resources.Vitality.Bars,
                bar => Assert.Equal(8_000m, bar.Maximum),
                bar => Assert.Equal(8_000m, bar.Maximum),
                bar => Assert.Equal(8_000m, bar.Maximum));
            Assert.Equal(2_400m, bossContext.Value.Resources.Posture.Maximum);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Restored_combatant_reattachment_preserves_current_temporal_state()
    {
        var path = CreateTemporaryPath();
        try
        {
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.MagicSwordsman,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.MagicSwordsman));
            var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
            var firstRuntime = new HeadlessCombatRuntime(path, 60m);
            firstRuntime.PlayerCharacters.Save(player);
            firstRuntime.RegisterCombatant(definition);
            firstRuntime.SetCombatantActive(player.Id, false);

            var restoredRuntime = new HeadlessCombatRuntime(path, 60m);
            restoredRuntime.AttachRestoredCombatant(definition);

            var inactive = restoredRuntime.CreateImpactContext(player.Id);
            Assert.True(inactive.IsFailure);
            Assert.Equal("combatant.not_active", inactive.Error!.Code);

            restoredRuntime.SetCombatantActive(player.Id, true);
            var attached = restoredRuntime.CreateImpactContext(player.Id);
            Assert.True(attached.IsSuccess);
            Assert.Equal(2L, attached.Value.StateRevision);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Rejects_duplicate_registration_and_unattached_context_requests()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var id = EntityId.New();
            var definition = new CombatantDefinition(
                id, CombatantRole.Enemy,
                new CharacterAttributes(10, 10, 10, 10, 10, 10, 10, 10),
                100m, 2m);

            runtime.RegisterCombatant(definition);
            Assert.Throws<InvalidOperationException>(() => runtime.RegisterCombatant(definition));

            var missing = runtime.CreateImpactContext(EntityId.New());
            Assert.True(missing.IsFailure);
            Assert.Equal("combatant.definition_not_attached", missing.Error!.Code);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Rejects_restored_state_when_authoritative_attributes_no_longer_match()
    {
        var path = CreateTemporaryPath();
        try
        {
            var id = EntityId.New();
            var player = new PlayerCharacter(
                id,
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var original = new CombatantDefinition(
                id, CombatantRole.Player, player.Attributes, 100m, 2m);
            var changed = new CombatantDefinition(
                id, CombatantRole.Player,
                new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99),
                100m, 2m);

            var firstRuntime = new HeadlessCombatRuntime(path, 60m);
            firstRuntime.PlayerCharacters.Save(player);
            firstRuntime.RegisterCombatant(original);
            var restoredRuntime = new HeadlessCombatRuntime(path, 60m);

            var exception = Assert.Throws<InvalidOperationException>(
                () => restoredRuntime.AttachRestoredCombatant(changed));

            Assert.Contains("resource-statistics contract", exception.Message);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Register_rejects_saved_survival_with_mismatched_posture_resource_identity_without_publishing_projection()
    {
        var player = new PlayerCharacter(
            EntityId.New(),
            PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
        var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var configured = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var mismatched = new CombatantResourceState(
            configured.Vitality,
            new ResourcePool(
                new ResourceId("foreign-posture"),
                configured.Posture.Current,
                configured.Posture.Maximum));
        var survivalRepository = new InMemoryPlayerCombatSurvivalStateRepository();
        survivalRepository.SaveCombatSurvivalState(
            new PlayerCombatSurvivalState(player.Id, mismatched));
        var temporalStore = new InMemoryCombatTemporalStateStore();
        var cache = new DerivedStatisticsProjectionCache();
        var service = new CombatantRegistrationService(
            temporalStore,
            () => SimulationInstant.Zero,
            statisticsProjectionCache: cache,
            combatSurvivalRepository: survivalRepository);

        Assert.Throws<InvalidOperationException>(() => service.Register(definition));

        Assert.False(temporalStore.TryGet(player.Id, out _));
        Assert.Throws<KeyNotFoundException>(() => cache.Get(player.Id));
    }

    [Fact]
    public void Attach_restored_rejects_temporal_state_with_mismatched_posture_resource_identity_without_publishing_projection()
    {
        var player = new PlayerCharacter(
            EntityId.New(),
            PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
        var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var configured = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
        var mismatched = new CombatantResourceState(
            configured.Vitality,
            new ResourcePool(
                new ResourceId("foreign-posture"),
                configured.Posture.Current,
                configured.Posture.Maximum));
        var temporalStore = new InMemoryCombatTemporalStateStore();
        temporalStore.Register(new CombatTemporalState(
            player.Id,
            mismatched,
            contracts.Resources,
            impactDebt: 0m,
            debtCapacity: 100m,
            debtDecayTimeSeconds: 2m,
            lastProcessedAt: SimulationInstant.Zero));
        var cache = new DerivedStatisticsProjectionCache();
        var service = new CombatantRegistrationService(
            temporalStore,
            () => SimulationInstant.Zero,
            statisticsProjectionCache: cache);

        Assert.Throws<InvalidOperationException>(() => service.AttachRestored(definition));

        Assert.Throws<KeyNotFoundException>(() => cache.Get(player.Id));
    }

    [Fact]
    public void Updating_attached_player_definition_commits_explicit_resource_transition_atomically()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
            runtime.RegisterCombatant(definition);

            var before = runtime.CreateImpactContext(player.Id).Value;
            var oldVitalityCurrent = before.Resources.Vitality.CurrentBar!.Current;
            var oldPostureCurrent = before.Resources.Posture.Current;

            Assert.True(player.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);
            var updatedDefinition = CombatantDefinition.ForPlayer(player, 100m, 2m);
            var contracts = new DerivedStatisticsContractFactory().Create(
                new DerivedStatisticsCalculator().Calculate(player.Attributes));
            var newProfile = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
            var updatedResources = new CombatantResourceState(
                new VitalityTrack(new[]
                {
                    new ResourcePool(
                        newProfile.Vitality.CurrentBar!.Id,
                        oldVitalityCurrent,
                        newProfile.Vitality.CurrentBar.Maximum)
                }),
                new ResourcePool(
                    newProfile.Posture.Id,
                    oldPostureCurrent,
                    newProfile.Posture.Maximum));

            var update = runtime.UpdateCombatantDefinition(updatedDefinition, updatedResources);

            Assert.True(update.IsSuccess);
            Assert.Equal(before.StateRevision + 1, update.Value);
            var after = runtime.CreateImpactContext(player.Id).Value;
            Assert.Equal(player.Attributes, after.Attributes);
            Assert.Equal(oldVitalityCurrent, after.Resources.Vitality.CurrentBar!.Current);
            Assert.True(after.Resources.Vitality.CurrentBar.Maximum > before.Resources.Vitality.CurrentBar.Maximum);
            Assert.Equal(oldPostureCurrent, after.Resources.Posture.Current);
            Assert.Equal(newProfile.Posture.Maximum, after.Resources.Posture.Maximum);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Updating_attached_definition_rejects_implicit_resource_capacity_transition()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            var before = runtime.CreateImpactContext(player.Id).Value;
            Assert.True(player.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);
            var updatedDefinition = CombatantDefinition.ForPlayer(player, 100m, 2m);

            var update = runtime.UpdateCombatantDefinition(updatedDefinition, before.Resources);

            Assert.True(update.IsFailure);
            Assert.Equal("combatant.resource_transition_mismatch", update.Error!.Code);
            var after = runtime.CreateImpactContext(player.Id).Value;
            Assert.Equal(before.StateRevision, after.StateRevision);
            Assert.Equal(before.Attributes, after.Attributes);
            Assert.Equal(before.Resources, after.Resources);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }


    [Fact]
    public void Updating_definition_after_temporal_cas_conflict_does_not_publish_candidate_statistics()
    {
        var entityId = EntityId.New();
        var player = new PlayerCharacter(
            entityId,
            PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
        var initialDefinition = CombatantDefinition.ForPlayer(player, 100m, 2m);
        var innerStore = new InMemoryCombatTemporalStateStore();
        var conflictingStore = new ConflictOnNextCommitStore(innerStore);
        var cache = new DerivedStatisticsProjectionCache();
        var service = new CombatantRegistrationService(
            conflictingStore,
            () => SimulationInstant.Zero,
            statisticsProjectionCache: cache);

        service.Register(initialDefinition);
        var registeredProjection = cache.Get(entityId);
        var registeredVitality = registeredProjection.Snapshot[DerivedStatisticId.MaximumVitality].Value;
        var registeredRevision = registeredProjection.Revision;

        Assert.True(player.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);
        var updatedDefinition = CombatantDefinition.ForPlayer(player, 100m, 2m);
        var contracts = new DerivedStatisticsContractFactory().Create(
            new DerivedStatisticsCalculator().Calculate(player.Attributes));
        var newProfile = new CombatantResourceFactory().Create(entityId, contracts.Resources);
        Assert.True(innerStore.TryGet(entityId, out var currentState));
        var updatedResources = new CombatantResourceState(
            new VitalityTrack(new[]
            {
                new ResourcePool(
                    newProfile.Vitality.CurrentBar!.Id,
                    currentState!.Resources.Vitality.CurrentBar!.Current,
                    newProfile.Vitality.CurrentBar.Maximum)
            }),
            new ResourcePool(
                newProfile.Posture.Id,
                currentState.Resources.Posture.Current,
                newProfile.Posture.Maximum));

        conflictingStore.ConflictOnNextCommit = true;
        var update = service.UpdateDefinition(updatedDefinition, updatedResources);

        Assert.True(update.IsFailure);
        Assert.Equal("combatant.revision_conflict", update.Error!.Code);

        var projectionAfterConflict = cache.Get(entityId);
        Assert.Equal(registeredRevision, projectionAfterConflict.Revision);
        Assert.Equal(
            registeredVitality,
            projectionAfterConflict.Snapshot[DerivedStatisticId.MaximumVitality].Value);
        Assert.True(innerStore.TryGet(entityId, out var stateAfterConflict));
        Assert.Equal(currentState.Revision + 1, stateAfterConflict!.Revision);
    }

    private sealed class InMemoryPlayerCombatSurvivalStateRepository : IPlayerCombatSurvivalStateRepository
    {
        private readonly Dictionary<EntityId, PlayerCombatSurvivalState> _states = [];

        public void SaveCombatSurvivalState(PlayerCombatSurvivalState state) =>
            _states[state.PlayerId] = state;

        public PlayerCombatSurvivalState? LoadCombatSurvivalState(EntityId playerId) =>
            _states.GetValueOrDefault(playerId);

        public IReadOnlyList<PlayerCombatSurvivalState> LoadAllCombatSurvivalStates() =>
            Array.AsReadOnly(_states.Values.OrderBy(state => state.PlayerId.Value).ToArray());

        public bool DeleteCombatSurvivalState(EntityId playerId) =>
            _states.Remove(playerId);
    }

    private sealed class ConflictOnNextCommitStore : ICombatTemporalStateStore
    {
        private readonly InMemoryCombatTemporalStateStore _inner;

        public ConflictOnNextCommitStore(InMemoryCombatTemporalStateStore inner) =>
            _inner = inner;

        public bool ConflictOnNextCommit { get; set; }
        public SimulationInstant CurrentInstant => _inner.CurrentInstant;
        public void SetCurrentInstant(SimulationInstant instant) => _inner.SetCurrentInstant(instant);
        public IReadOnlyList<CombatTemporalState> GetAllCombatants() => _inner.GetAllCombatants();
        public IReadOnlyList<CombatTemporalState> GetActiveCombatants() => _inner.GetActiveCombatants();
        public bool TryGet(EntityId entityId, out CombatTemporalState? state) => _inner.TryGet(entityId, out state);
        public void Register(CombatTemporalState state) => _inner.Register(state);
        public void SetActive(EntityId entityId, bool isActive, SimulationInstant currentInstant) =>
            _inner.SetActive(entityId, isActive, currentInstant);
        public void Update(EntityId entityId, CombatantResourceState resources, decimal impactDebt) =>
            _inner.Update(entityId, resources, impactDebt);
        public void RecordImpact(EntityId entityId, CombatantResourceState resources, decimal impactDebt, decimal posturePressureApplied) =>
            _inner.RecordImpact(entityId, resources, impactDebt, posturePressureApplied);
        public bool CommitImpactBatch(Guid impactId, IReadOnlyList<CombatantImpactStateMutation> mutations, CombatImpactResolutionResult resolution) =>
            _inner.CommitImpactBatch(impactId, mutations, resolution);
        public bool CommitImpactBatch(Guid impactId, IReadOnlyList<CombatantImpactStateMutation> mutations, CombatImpactResolutionResult resolution, string requestFingerprint) =>
            _inner.CommitImpactBatch(impactId, mutations, resolution, requestFingerprint);
        public IReadOnlyList<CombatImpactOutboxEntry> GetPendingImpactOutbox() => _inner.GetPendingImpactOutbox();
        public bool MarkImpactOutboxDelivered(Guid impactId) => _inner.MarkImpactOutboxDelivered(impactId);

        public bool TryCommit(CombatTemporalState expectedState, CombatTemporalState updatedState)
        {
            if (ConflictOnNextCommit)
            {
                ConflictOnNextCommit = false;
                _inner.RecordImpact(
                    expectedState.EntityId,
                    expectedState.Resources,
                    expectedState.ImpactDebt,
                    posturePressureApplied: 0m);
            }

            return _inner.TryCommit(expectedState, updatedState);
        }
    }

    private static string CreateTemporaryPath() =>
        Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "combat-temporal.json");

    private static void DeleteTemporaryDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
