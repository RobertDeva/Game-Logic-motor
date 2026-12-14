using MythicalExodus.Application.Calculations;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatImpactOutboxDispatcherTests
{
    private readonly ITestOutputHelper _output;

    public CombatImpactOutboxDispatcherTests(ITestOutputHelper output) =>
        _output = output;

    [Fact]
    public void Failed_delivery_remains_pending_and_retry_does_not_reapply_state_or_duplicate_idempotent_event()
    {
        var state = CreateState();
        var store = new InMemoryCombatTemporalStateStore();
        store.Register(state);
        var updatedResources = state.Resources.TrySetPostureValue(25m);
        Assert.True(updatedResources.IsSuccess);
        var impactId = Guid.NewGuid();
        var resolution = CreateResolution(updatedResources.Value);
        var mutation = new CombatantImpactStateMutation(
            state.EntityId,
            CombatantRole.Player,
            state.Revision,
            updatedResources.Value,
            0.25m,
            25m,
            true);

        Assert.True(store.CommitImpactBatch(impactId, [mutation], resolution));

        var eligibilitySink = new TestEligibilitySink();
        var eventSink = new IdempotentFailOnceEventSink();
        var dispatcher = new CombatImpactOutboxDispatcher(store, eligibilitySink, eventSink);

        Assert.Throws<InvalidOperationException>(() => dispatcher.DispatchPending());
        Assert.Single(store.GetPendingImpactOutbox());
        Assert.Equal(1, Assert.Single(store.GetAllCombatants()).Revision);

        Assert.Equal(1, dispatcher.DispatchPending());
        Assert.Empty(store.GetPendingImpactOutbox());
        Assert.Equal(1, Assert.Single(store.GetAllCombatants()).Revision);
        Assert.Equal(2, eligibilitySink.DeliveryCount);
        Assert.Single(eventSink.PublishedIds);
        Assert.Contains(impactId, eventSink.PublishedIds);
    }

    [Fact]
    public void Large_outbox_batch_retries_after_mid_stream_failure_without_losing_or_duplicating_events()
    {
        const int impactCount = 2_000;
        const int failOnAcceptedPublication = 513;

        var state = CreateState();
        var store = new InMemoryCombatTemporalStateStore();
        store.Register(state);
        var resolution = CreateResolution(state.Resources);
        var impactIds = Enumerable.Range(0, impactCount)
            .Select(_ => Guid.NewGuid())
            .ToArray();

        foreach (var impactId in impactIds)
            Assert.True(store.CommitImpactBatch(
                impactId,
                Array.Empty<CombatantImpactStateMutation>(),
                resolution));

        var eventSink = new FailOnceAcknowledgingEventSink(failOnAcceptedPublication);
        var dispatcher = new CombatImpactOutboxDispatcher(
            store,
            new TestEligibilitySink(),
            eventSink);

        Assert.Throws<InvalidOperationException>(() => dispatcher.DispatchPending());

        Assert.Equal(impactCount - (failOnAcceptedPublication - 1), store.GetPendingImpactOutbox().Count);
        Assert.Equal(failOnAcceptedPublication - 1, eventSink.AcknowledgedIds.Count);

        Assert.Equal(
            impactCount - (failOnAcceptedPublication - 1),
            dispatcher.DispatchPending());

        Assert.Empty(store.GetPendingImpactOutbox());
        Assert.Equal(impactCount, eventSink.PublishedIds.Count);
        Assert.Equal(impactCount, eventSink.AcknowledgedIds.Count);
        Assert.Equal(impactIds, eventSink.PublishedIdsInFirstAcceptanceOrder);
        Assert.Equal(impactIds, eventSink.AcknowledgedIdsInOrder);
        Assert.Equal(impactCount + 1, eventSink.PublishCallCount);
        Assert.Equal(0, dispatcher.DispatchPending());
    }

    [Fact]
    public void Sqlite_outbox_survives_restart_and_resumes_after_acceptance_before_acknowledgement()
    {
        const int impactCount = 128;
        const int failOnAcceptedPublication = 65;

        var directory = Path.Combine(
            Path.GetTempPath(),
            "MythicalExodus-OutboxStress",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "save.sqlite3");

        try
        {
            var state = CreateState();
            var resolution = CreateResolution(state.Resources);
            var impactIds = Enumerable.Range(0, impactCount)
                .Select(_ => Guid.NewGuid())
                .ToArray();

            var firstStore = new SqliteCombatTemporalStateStore(databasePath, "phase-1");
            foreach (var impactId in impactIds)
                Assert.True(firstStore.CommitImpactBatch(
                    impactId,
                    Array.Empty<CombatantImpactStateMutation>(),
                    resolution));

            var eventSink = new FailOnceAcknowledgingEventSink(failOnAcceptedPublication);
            var eligibilitySink = new TestEligibilitySink();
            var firstDispatcher = new CombatImpactOutboxDispatcher(
                firstStore,
                eligibilitySink,
                eventSink);

            Assert.Throws<InvalidOperationException>(() => firstDispatcher.DispatchPending());
            Assert.Equal(impactCount - (failOnAcceptedPublication - 1),
                firstStore.GetPendingImpactOutbox().Count);
            Assert.Equal(failOnAcceptedPublication - 1, eventSink.AcknowledgedIds.Count);

            var restartedStore = new SqliteCombatTemporalStateStore(databasePath, "phase-1");
            Assert.Equal(impactCount - (failOnAcceptedPublication - 1),
                restartedStore.GetPendingImpactOutbox().Count);

            var restartedDispatcher = new CombatImpactOutboxDispatcher(
                restartedStore,
                eligibilitySink,
                eventSink);
            Assert.Equal(
                impactCount - (failOnAcceptedPublication - 1),
                restartedDispatcher.DispatchPending());

            Assert.Empty(restartedStore.GetPendingImpactOutbox());
            Assert.Equal(impactCount, eventSink.PublishedIds.Count);
            Assert.Equal(impactCount, eventSink.AcknowledgedIds.Count);
            Assert.Equal(impactIds, eventSink.PublishedIdsInFirstAcceptanceOrder);
            Assert.Equal(impactIds, eventSink.AcknowledgedIdsInOrder);

            var finalStore = new SqliteCombatTemporalStateStore(databasePath, "phase-1");
            Assert.Empty(finalStore.GetPendingImpactOutbox());

            // The committed-ID ledger must survive restart as well: replaying a
            // fully acknowledged impact cannot recreate an outbox entry.
            Assert.True(finalStore.CommitImpactBatch(
                impactIds[0],
                Array.Empty<CombatantImpactStateMutation>(),
                resolution));
            Assert.Empty(finalStore.GetPendingImpactOutbox());
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }


    [Fact]
    public void Impact_batch_rejects_stale_second_participant_without_mutating_either_combatant()
    {
        var attacker = CreateState();
        var defender = CreateState();
        var store = new InMemoryCombatTemporalStateStore();
        store.Register(attacker);
        store.Register(defender);

        var attackerResources = attacker.Resources.TrySetPostureValue(30m);
        var defenderResources = defender.Resources.TrySetPostureValue(45m);
        Assert.True(attackerResources.IsSuccess);
        Assert.True(defenderResources.IsSuccess);

        var mutations = new[]
        {
            new CombatantImpactStateMutation(
                attacker.EntityId, CombatantRole.Player, attacker.Revision,
                attackerResources.Value, 0.20m, 30m, true),
            new CombatantImpactStateMutation(
                defender.EntityId, CombatantRole.Enemy, defender.Revision + 1,
                defenderResources.Value, 0.35m, 45m, false)
        };

        Assert.False(store.CommitImpactBatch(
            Guid.NewGuid(), mutations, CreateResolution(defenderResources.Value)));

        Assert.True(store.TryGet(attacker.EntityId, out var storedAttacker));
        Assert.True(store.TryGet(defender.EntityId, out var storedDefender));
        Assert.Equal(attacker.Revision, storedAttacker!.Revision);
        Assert.Equal(defender.Revision, storedDefender!.Revision);
        Assert.Equal(attacker.Resources, storedAttacker.Resources);
        Assert.Equal(defender.Resources, storedDefender.Resources);
        Assert.Empty(store.GetPendingImpactOutbox());
    }

    [Fact]
    public void Sqlite_impact_batch_persists_both_participants_and_outbox_as_one_transaction()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "MythicalExodus-AtomicImpact",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var databasePath = Path.Combine(directory, "save.sqlite3");

        try
        {
            var attacker = CreateState();
            var defender = CreateState();
            var store = new SqliteCombatTemporalStateStore(databasePath, "atomic-impact");
            store.Register(attacker);
            store.Register(defender);

            var attackerResources = attacker.Resources.TrySetPostureValue(30m);
            var defenderResources = defender.Resources.TrySetPostureValue(45m);
            Assert.True(attackerResources.IsSuccess);
            Assert.True(defenderResources.IsSuccess);

            var impactId = Guid.NewGuid();
            var resolution = CreateResolution(defenderResources.Value);
            var staleMutations = new[]
            {
                new CombatantImpactStateMutation(
                    attacker.EntityId, CombatantRole.Player, attacker.Revision,
                    attackerResources.Value, 0.20m, 30m, true),
                new CombatantImpactStateMutation(
                    defender.EntityId, CombatantRole.Enemy, defender.Revision + 1,
                    defenderResources.Value, 0.35m, 45m, false)
            };

            Assert.False(store.CommitImpactBatch(impactId, staleMutations, resolution));
            Assert.True(store.TryGet(attacker.EntityId, out var unchangedAttacker));
            Assert.True(store.TryGet(defender.EntityId, out var unchangedDefender));
            Assert.Equal(attacker.Revision, unchangedAttacker!.Revision);
            Assert.Equal(defender.Revision, unchangedDefender!.Revision);
            Assert.Empty(store.GetPendingImpactOutbox());

            var validMutations = new[]
            {
                staleMutations[0],
                staleMutations[1] with { ExpectedRevision = defender.Revision }
            };
            Assert.True(store.CommitImpactBatch(impactId, validMutations, resolution));

            var reopened = new SqliteCombatTemporalStateStore(databasePath, "atomic-impact");
            Assert.True(reopened.TryGet(attacker.EntityId, out var persistedAttacker));
            Assert.True(reopened.TryGet(defender.EntityId, out var persistedDefender));
            Assert.Equal(1, persistedAttacker!.Revision);
            Assert.Equal(1, persistedDefender!.Revision);
            Assert.Equal(30m, persistedAttacker.Resources.Posture.Current);
            Assert.Equal(45m, persistedDefender.Resources.Posture.Current);
            var pending = Assert.Single(reopened.GetPendingImpactOutbox());
            Assert.Equal(impactId, pending.ImpactId);
            Assert.Equal(
                new[] { attacker.EntityId, defender.EntityId }.OrderBy(id => id.Value),
                pending.EligibilityUpdates.Select(update => update.EntityId).OrderBy(id => id.Value));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Sustained_acknowledged_impact_cycles_clear_pending_outbox_and_preserve_idempotency()
    {
        var store = new InMemoryCombatTemporalStateStore();
        var state = CreateState();
        var resolution = CreateResolution(state.Resources);
        const int impactCount = 10_000;
        var impactIds = new Guid[impactCount];

        for (var index = 0; index < impactCount; index++)
        {
            var impactId = Guid.NewGuid();
            impactIds[index] = impactId;

            Assert.True(store.CommitImpactBatch(
                impactId,
                Array.Empty<CombatantImpactStateMutation>(),
                resolution));
            Assert.True(store.MarkImpactOutboxDelivered(impactId));
        }

        Assert.Empty(store.GetPendingImpactOutbox());

        // Confirmed IDs remain part of the idempotency ledger after their outbox
        // entries have been removed. Replaying an old ID must not recreate an entry.
        Assert.True(store.CommitImpactBatch(
            impactIds[0],
            Array.Empty<CombatantImpactStateMutation>(),
            resolution));
        Assert.True(store.CommitImpactBatch(
            impactIds[^1],
            Array.Empty<CombatantImpactStateMutation>(),
            resolution));
        Assert.Empty(store.GetPendingImpactOutbox());
    }

    [Fact]
    public void Acknowledged_outbox_releases_pending_entries_and_reports_retained_ledger_memory()
    {
        const int impactCount = 10_000;
        var state = CreateState();
        var resolution = CreateResolution(state.Resources);

        ForceFullCollection();
        var baselineBytes = GC.GetTotalMemory(forceFullCollection: true);
        var store = new InMemoryCombatTemporalStateStore();

        for (var index = 0; index < impactCount; index++)
        {
            var impactId = Guid.NewGuid();
            Assert.True(store.CommitImpactBatch(
                impactId,
                Array.Empty<CombatantImpactStateMutation>(),
                resolution));
            Assert.True(store.MarkImpactOutboxDelivered(impactId));
        }

        ForceFullCollection();
        var retainedBytes = GC.GetTotalMemory(forceFullCollection: true) - baselineBytes;
        GC.KeepAlive(store);

        Assert.Empty(store.GetPendingImpactOutbox());
        _output.WriteLine(
            $"After {impactCount:N0} acknowledged impacts, retained managed memory " +
            $"for the in-memory store and committed-ID ledger was approximately {retainedBytes:N0} bytes.");
    }

    private static void ForceFullCollection()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private static CombatTemporalState CreateState()
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var statistics = new DerivedStatisticsContractFactory().Create(snapshot).Resources;
        var resources = new CombatantResourceState(
            new VitalityTrack([
                new ResourcePool(new ResourceId("vitality"), 100m, 100m)
            ]),
            new ResourcePool(new ResourceId("posture"), 0m, 100m));

        return new CombatTemporalState(
            EntityId.New(),
            resources,
            statistics,
            0m,
            100m,
            2m,
            SimulationInstant.Zero);
    }

    private static CombatImpactResolutionResult CreateResolution(CombatantResourceState state)
    {
        var offense = new OffensiveDamageCalculationResult([
            new OffensiveDamageComponentResult("test", 1m, 1m, 1m, 1m, 1m, 1m, 1m, 1m)
        ]);
        var impact = new CombatImpactResult(state, 0m, 0m, 25m, 0, EntityId.New());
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
            0.25m,
            0m);
    }

    private sealed class TestEligibilitySink : IMuertebenditaEligibilitySink
    {
        public int DeliveryCount { get; private set; }
        public Dictionary<EntityId, bool> Values { get; } = [];

        public void SetEligible(EntityId entityId, bool isEligible)
        {
            DeliveryCount++;
            Values[entityId] = isEligible;
        }
    }

    private sealed class FailOnceAcknowledgingEventSink(int failOnAcceptedPublication) :
        ICombatImpactEventSink,
        ICombatImpactEventAcknowledgementSink
    {
        private readonly HashSet<Guid> _published = [];
        private readonly HashSet<Guid> _acknowledged = [];

        public int PublishCallCount { get; private set; }
        public List<Guid> PublishedIdsInFirstAcceptanceOrder { get; } = [];
        public List<Guid> AcknowledgedIdsInOrder { get; } = [];
        public IReadOnlySet<Guid> PublishedIds => _published;
        public IReadOnlySet<Guid> AcknowledgedIds => _acknowledged;

        public void Publish(Guid impactId, CombatImpactResolutionResult impact)
        {
            PublishCallCount++;
            if (!_published.Add(impactId))
                return;

            PublishedIdsInFirstAcceptanceOrder.Add(impactId);
            if (_published.Count == failOnAcceptedPublication)
                throw new InvalidOperationException("Simulated process failure after consumer acceptance.");
        }

        public void Acknowledge(Guid impactId)
        {
            if (_acknowledged.Add(impactId))
                AcknowledgedIdsInOrder.Add(impactId);
        }
    }

    private sealed class IdempotentFailOnceEventSink : ICombatImpactEventSink
    {
        private bool _failNext = true;
        public HashSet<Guid> PublishedIds { get; } = [];

        public void Publish(Guid impactId, CombatImpactResolutionResult impact)
        {
            if (!PublishedIds.Add(impactId))
                return;

            if (_failNext)
            {
                _failNext = false;
                throw new InvalidOperationException("Simulated crash after event acceptance.");
            }
        }
    }
}
