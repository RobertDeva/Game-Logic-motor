using System.Text.Json;
using System.Text.Json.Nodes;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class JsonCombatTemporalStateStoreTests
{
    [Fact]
    public void Registered_combatant_state_survives_repository_reconstruction()
    {
        var path = CreateTemporaryPath();
        try
        {
            var initial = CreateState(
                entityId: EntityId.New(),
                lastProcessedAt: new SimulationInstant(42),
                postureCurrent: 150m,
                impactDebt: 0.42m,
                pressureReceived: true,
                revision: 7);
            var store = new JsonCombatTemporalStateStore(path);

            store.Register(initial);

            Assert.Equal(new SimulationInstant(42), store.CurrentInstant);
            var reloaded = new JsonCombatTemporalStateStore(path);
            Assert.Equal(new SimulationInstant(42), reloaded.CurrentInstant);
            var restored = Assert.Single(reloaded.GetActiveCombatants());

            Assert.Equal(initial.EntityId, restored.EntityId);
            Assert.Equal(initial.Resources.Vitality.Bars.ToArray(), restored.Resources.Vitality.Bars.ToArray());
            Assert.Equal(initial.Resources.Posture, restored.Resources.Posture);
            Assert.Equal(initial.ResourceStatistics, restored.ResourceStatistics);
            Assert.Equal(initial.ImpactDebt, restored.ImpactDebt);
            Assert.Equal(initial.DebtCapacity, restored.DebtCapacity);
            Assert.Equal(initial.DebtDecayTimeSeconds, restored.DebtDecayTimeSeconds);
            Assert.Equal(initial.LastProcessedAt, restored.LastProcessedAt);
            Assert.Equal(initial.PressureReceivedSinceLastUpdate, restored.PressureReceivedSinceLastUpdate);
            Assert.Equal(initial.Revision, restored.Revision);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Schema_one_documents_migrate_to_active_combatants_and_restore_the_latest_tick()
    {
        var path = CreateTemporaryPath();
        try
        {
            var initial = CreateState(EntityId.New(), new SimulationInstant(42), 100m, 0m);
            var store = new JsonCombatTemporalStateStore(path);
            store.Register(initial);

            var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            document["SchemaVersion"] = 1;
            document.Remove("CurrentTick");
            document.Remove("TicksPerSecond");
            document["Combatants"]!.AsArray()[0]!.AsObject().Remove("IsActive");
            File.WriteAllText(path, document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

            var migrated = new JsonCombatTemporalStateStore(path);

            Assert.Equal(new SimulationInstant(42), migrated.CurrentInstant);
            Assert.Single(migrated.GetAllCombatants());
            Assert.Single(migrated.GetActiveCombatants());
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Schema_three_migration_preserves_the_persisted_tick_rate()
    {
        var path = CreateTemporaryPath();
        try
        {
            var store = new JsonCombatTemporalStateStore(path);
            store.ConfigureTickRate(60m);
            store.Register(CreateState(EntityId.New(), SimulationInstant.Zero, 100m, 0m));

            var document = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            document["SchemaVersion"] = 3;
            document.Remove("CommittedImpactIds");
            document.Remove("PendingImpactOutbox");
            File.WriteAllText(path, document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

            var migrated = new JsonCombatTemporalStateStore(path);

            Assert.Equal(60m, migrated.TicksPerSecond);
            Assert.Throws<InvalidOperationException>(() => migrated.ConfigureTickRate(30m));
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Global_clock_checkpoint_is_persisted_without_any_combatants()
    {
        var path = CreateTemporaryPath();
        try
        {
            var store = new JsonCombatTemporalStateStore(path);
            store.SetCurrentInstant(new SimulationInstant(75));

            var reloaded = new JsonCombatTemporalStateStore(path);

            Assert.Equal(new SimulationInstant(75), reloaded.CurrentInstant);
            Assert.Empty(reloaded.GetAllCombatants());
            Assert.Empty(reloaded.GetActiveCombatants());
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Impact_and_temporal_commits_are_persisted_with_revision_checks()
    {
        var path = CreateTemporaryPath();
        try
        {
            var initial = CreateState(EntityId.New(), SimulationInstant.Zero, 100m, 0.8m);
            var store = new JsonCombatTemporalStateStore(path);
            store.Register(initial);

            var pressuredResources = initial.Resources.TrySetPostureValue(120m);
            Assert.True(pressuredResources.IsSuccess);
            store.RecordImpact(initial.EntityId, pressuredResources.Value, 0.65m, posturePressureApplied: 20m);

            var afterImpact = Assert.Single(store.GetActiveCombatants());
            Assert.Equal(1, afterImpact.Revision);
            Assert.Equal(0.65m, afterImpact.ImpactDebt);
            Assert.True(afterImpact.PressureReceivedSinceLastUpdate);

            var staleCandidate = CreateTemporalUpdate(afterImpact, new SimulationInstant(60));
            store.RecordImpact(
                initial.EntityId,
                afterImpact.Resources,
                afterImpact.ImpactDebt,
                posturePressureApplied: 0m);
            Assert.False(store.TryCommit(afterImpact, staleCandidate));

            var current = Assert.Single(store.GetActiveCombatants());
            var validCandidate = CreateTemporalUpdate(current, new SimulationInstant(60));
            Assert.True(store.TryCommit(current, validCandidate));

            var reloaded = new JsonCombatTemporalStateStore(path);
            var restored = Assert.Single(reloaded.GetActiveCombatants());
            Assert.Equal(new SimulationInstant(60), restored.LastProcessedAt);
            Assert.Equal(validCandidate.Resources.Vitality.Bars.ToArray(), restored.Resources.Vitality.Bars.ToArray());
            Assert.Equal(validCandidate.Resources.Posture, restored.Resources.Posture);
            Assert.Equal(validCandidate.ImpactDebt, restored.ImpactDebt);
            Assert.False(restored.PressureReceivedSinceLastUpdate);
            Assert.Equal(validCandidate.Revision, restored.Revision);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }


    [Fact]
    public void Impact_batch_rejects_stale_participant_without_mutating_either_combatant()
    {
        var path = CreateTemporaryPath();
        try
        {
            var attacker = CreateState(EntityId.New(), SimulationInstant.Zero, 100m, 0.2m);
            var defender = CreateState(EntityId.New(), SimulationInstant.Zero, 100m, 0.3m);
            var store = new JsonCombatTemporalStateStore(path);
            store.Register(attacker);
            store.Register(defender);

            var attackerResources = attacker.Resources.TrySetPostureValue(80m);
            var defenderResources = defender.Resources.TrySetPostureValue(60m);
            Assert.True(attackerResources.IsSuccess);
            Assert.True(defenderResources.IsSuccess);

            store.RecordImpact(attacker.EntityId, attacker.Resources, attacker.ImpactDebt, 0m);
            var staleBatch = new[]
            {
                new CombatantImpactStateMutation(
                    attacker.EntityId, CombatantRole.Player, 0,
                    attackerResources.Value, 0.1m, 20m, false),
                new CombatantImpactStateMutation(
                    defender.EntityId, CombatantRole.Enemy, 0,
                    defenderResources.Value, 0.1m, 40m, false)
            };

            Assert.False(store.CommitImpactBatch(Guid.NewGuid(), staleBatch, CreateImpactResolution(attacker.Resources)));
            var currentAttacker = Assert.Single(store.GetAllCombatants(), x => x.EntityId == attacker.EntityId);
            var currentDefender = Assert.Single(store.GetAllCombatants(), x => x.EntityId == defender.EntityId);
            Assert.Equal(attacker.Resources.Posture, currentAttacker.Resources.Posture);
            Assert.Equal(defender.Resources.Posture, currentDefender.Resources.Posture);
            Assert.Equal(0.2m, currentAttacker.ImpactDebt);
            Assert.Equal(0.3m, currentDefender.ImpactDebt);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Impact_idempotency_compares_request_fingerprint_not_recomputed_mutable_result()
    {
        var path = CreateTemporaryPath();
        try
        {
            var attacker = CreateState(EntityId.New(), SimulationInstant.Zero, 100m, 0.2m);
            var defender = CreateState(EntityId.New(), SimulationInstant.Zero, 100m, 0.3m);
            var store = new JsonCombatTemporalStateStore(path);
            store.Register(attacker);
            store.Register(defender);
            var impactId = Guid.NewGuid();
            const string requestFingerprint = "A1B2C3";
            var firstMutation = new CombatantImpactStateMutation(
                defender.EntityId, CombatantRole.Enemy, 0,
                defender.Resources, 0.2m, 0m, false);

            Assert.True(store.CommitImpactBatch(
                impactId, [firstMutation], CreateImpactResolution(defender.Resources), requestFingerprint));

            // A replay may recalculate a different resource result after a partial commit.
            // The stable request fingerprint makes it a no-op rather than applying it twice.
            var recalculatedMutation = new CombatantImpactStateMutation(
                defender.EntityId, CombatantRole.Enemy, 1,
                defender.Resources, 0.9m, 0m, true);
            Assert.True(store.CommitImpactBatch(
                impactId, [recalculatedMutation], CreateImpactResolution(attacker.Resources), requestFingerprint));

            Assert.Throws<InvalidOperationException>(() => store.CommitImpactBatch(
                impactId, [recalculatedMutation], CreateImpactResolution(attacker.Resources), "DIFFERENT"));

            var restored = Assert.Single(store.GetAllCombatants(), state => state.EntityId == defender.EntityId);
            Assert.Equal(1, restored.Revision);
            Assert.Equal(0.2m, restored.ImpactDebt);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Impact_batch_commits_all_participants_once_and_survives_restart()
    {
        var path = CreateTemporaryPath();
        try
        {
            var attacker = CreateState(EntityId.New(), SimulationInstant.Zero, 100m, 0.2m);
            var defender = CreateState(EntityId.New(), SimulationInstant.Zero, 100m, 0.3m);
            var store = new JsonCombatTemporalStateStore(path);
            store.Register(attacker);
            store.Register(defender);

            var attackerResources = attacker.Resources.TrySetPostureValue(80m);
            var defenderResources = defender.Resources.TrySetPostureValue(60m);
            Assert.True(attackerResources.IsSuccess);
            Assert.True(defenderResources.IsSuccess);
            var impactId = Guid.NewGuid();
            var batch = new[]
            {
                new CombatantImpactStateMutation(
                    attacker.EntityId, CombatantRole.Player, 0,
                    attackerResources.Value, 0.1m, 20m, false),
                new CombatantImpactStateMutation(
                    defender.EntityId, CombatantRole.Enemy, 0,
                    defenderResources.Value, 0.1m, 40m, true)
            };

            var resolution = CreateImpactResolution(defender.Resources);
            Assert.True(store.CommitImpactBatch(impactId, batch, resolution));
            Assert.True(store.CommitImpactBatch(impactId, batch, resolution));
            Assert.Throws<InvalidOperationException>(() => store.CommitImpactBatch(
                impactId,
                new[]
                {
                    new CombatantImpactStateMutation(
                        attacker.EntityId, CombatantRole.Player, 1,
                        attacker.Resources, 0.9m, 0m, false)
                },
                resolution));

            var reloaded = new JsonCombatTemporalStateStore(path);
            var restoredAttacker = Assert.Single(reloaded.GetAllCombatants(), x => x.EntityId == attacker.EntityId);
            var restoredDefender = Assert.Single(reloaded.GetAllCombatants(), x => x.EntityId == defender.EntityId);
            Assert.Equal(1, restoredAttacker.Revision);
            Assert.Equal(1, restoredDefender.Revision);
            Assert.Equal(80m, restoredAttacker.Resources.Posture.Current);
            Assert.Equal(60m, restoredDefender.Resources.Posture.Current);
            Assert.Equal(0.1m, restoredAttacker.ImpactDebt);
            Assert.Equal(0.1m, restoredDefender.ImpactDebt);
            Assert.True(restoredAttacker.PressureReceivedSinceLastUpdate);
            Assert.True(restoredDefender.PressureReceivedSinceLastUpdate);

            var pending = Assert.Single(reloaded.GetPendingImpactOutbox());
            Assert.Equal(impactId, pending.ImpactId);
            Assert.Equal(2, pending.EligibilityUpdates.Count);
            Assert.Equal(0m, pending.Resolution.DamageAfterActionCap);
            Assert.True(reloaded.MarkImpactOutboxDelivered(impactId));
            Assert.Empty(new JsonCombatTemporalStateStore(path).GetPendingImpactOutbox());
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Duplicate_combatant_registration_is_rejected()
    {
        var path = CreateTemporaryPath();
        try
        {
            var state = CreateState(EntityId.New(), SimulationInstant.Zero, 100m, 0m);
            var store = new JsonCombatTemporalStateStore(path);
            store.Register(state);

            Assert.Throws<InvalidOperationException>(() => store.Register(state));
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    private static CombatImpactResolutionResult CreateImpactResolution(CombatantResourceState state)
    {
        var offense = new OffensiveDamageCalculationResult([
            new OffensiveDamageComponentResult("test", 1m, 1m, 1m, 1m, 1m, 1m, 1m, 1m)
        ]);
        var impact = new CombatImpactResult(state, 0m, 0m, 0m, 0, EntityId.New());
        return new CombatImpactResolutionResult(
            offense,
            Array.Empty<EnergyAffinityResult>(),
            null,
            null,
            impact,
            null,
            0m,
            0m,
            false,
            0m,
            0m,
            0m,
            0m,
            0m);
    }

    private static CombatTemporalState CreateTemporalUpdate(
        CombatTemporalState current,
        SimulationInstant processedAt) =>
        new(
            current.EntityId,
            current.Resources,
            current.ResourceStatistics,
            impactDebt: current.ImpactDebt * 0.5m,
            current.DebtCapacity,
            current.DebtDecayTimeSeconds,
            processedAt,
            pressureReceivedSinceLastUpdate: false,
            revision: checked(current.Revision + 1));

    [Fact]
    public void Schema_five_documents_migrate_to_schema_nine_with_empty_player_wallet_and_energy_collections()
    {
        var path = CreateTemporaryPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var legacyDocument = new
            {
                SchemaVersion = 5,
                CurrentTick = 12L,
                TicksPerSecond = 60m,
                Combatants = Array.Empty<object>(),
                CommittedImpactIds = Array.Empty<Guid>(),
                PendingImpactOutbox = Array.Empty<object>()
            };
            File.WriteAllText(path, JsonSerializer.Serialize(legacyDocument));

            var store = new JsonCombatTemporalStateStore(path);
            store.SetCurrentInstant(new SimulationInstant(13));

            using var migrated = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(9, migrated.RootElement.GetProperty("SchemaVersion").GetInt32());
            Assert.Equal(13, migrated.RootElement.GetProperty("CurrentTick").GetInt64());
            Assert.Equal(0, migrated.RootElement.GetProperty("PlayerCharacters").GetArrayLength());
            Assert.Equal(0, migrated.RootElement.GetProperty("SoulWallets").GetArrayLength());
            Assert.Equal(0, migrated.RootElement.GetProperty("PlayerEnergyStates").GetArrayLength());
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    private static CombatTemporalState CreateState(
        EntityId entityId,
        SimulationInstant lastProcessedAt,
        decimal postureCurrent,
        decimal impactDebt,
        bool pressureReceived = false,
        long revision = 0)
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var statistics = new DerivedStatisticsContractFactory().Create(snapshot).Resources;
        var resources = new CombatantResourceState(
            new VitalityTrack([
                new ResourcePool(new ResourceId("vitality-active"), 4m, 10m),
                new ResourcePool(new ResourceId("vitality-next"), 10m, 10m)
            ]),
            new ResourcePool(new ResourceId("posture"), postureCurrent, 275m));

        return new CombatTemporalState(
            entityId,
            resources,
            statistics,
            impactDebt,
            debtCapacity: 100m,
            debtDecayTimeSeconds: 2m,
            lastProcessedAt,
            pressureReceived,
            revision);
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
