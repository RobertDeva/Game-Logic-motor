using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Calculations;
using MythicalExodus.Application.Time;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatTemporalCoordinatorTests
{
    [Fact]
    public void Processes_normal_posture_recovery_and_impact_debt_from_logical_time()
    {
        var clock = new ManualGameClock();
        var store = new InMemoryCombatTemporalStateStore();
        var state = CreateState(clock.Now, postureCurrent: 100m, impactDebt: 0.8m);
        store.Register(state);
        var coordinator = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));

        clock.Advance(SimulationDuration.FromTicks(60));
        var result = coordinator.ProcessElapsedTime();

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.ProcessedCombatants);
        var updated = Assert.Single(store.GetActiveCombatants());
        Assert.Equal(78m, updated.Resources.Posture.Current);
        Assert.Equal((decimal)(0.8d * Math.Exp(-0.5d)), updated.ImpactDebt, 12);
        Assert.Equal(clock.Now, updated.LastProcessedAt);
        Assert.False(updated.PressureReceivedSinceLastUpdate);
    }

    [Fact]
    public void Uses_reduced_recovery_when_pressure_was_received_during_the_interval()
    {
        var clock = new ManualGameClock();
        var store = new InMemoryCombatTemporalStateStore();
        var state = CreateState(clock.Now, postureCurrent: 100m, impactDebt: 0.8m);
        store.Register(state);

        var pressuredResources = state.Resources.TrySetPostureValue(110m);
        Assert.True(pressuredResources.IsSuccess);
        store.RecordImpact(state.EntityId, pressuredResources.Value, 0.8m, posturePressureApplied: 10m);

        var coordinator = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));
        clock.Advance(SimulationDuration.FromTicks(60));
        var result = coordinator.ProcessElapsedTime();

        Assert.True(result.IsSuccess);
        var updated = Assert.Single(store.GetActiveCombatants());
        Assert.Equal(107.8m, updated.Resources.Posture.Current);
        Assert.Equal((decimal)(0.8d * Math.Exp(-0.5d)), updated.ImpactDebt, 12);
        Assert.False(updated.PressureReceivedSinceLastUpdate);
    }

    [Fact]
    public void Does_not_clear_pending_pressure_when_no_logical_time_has_elapsed()
    {
        var clock = new ManualGameClock();
        var store = new InMemoryCombatTemporalStateStore();
        var state = CreateState(clock.Now, postureCurrent: 100m, impactDebt: 0m);
        store.Register(state);
        store.RecordImpact(state.EntityId, state.Resources, 0m, posturePressureApplied: 1m);

        var coordinator = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));
        var zeroElapsed = coordinator.ProcessElapsedTime();

        Assert.True(zeroElapsed.IsSuccess);
        Assert.Equal(0, zeroElapsed.Value.ProcessedCombatants);
        Assert.True(Assert.Single(store.GetActiveCombatants()).PressureReceivedSinceLastUpdate);

        clock.Advance(SimulationDuration.FromTicks(60));
        var elapsed = coordinator.ProcessElapsedTime();

        Assert.True(elapsed.IsSuccess);
        Assert.False(Assert.Single(store.GetActiveCombatants()).PressureReceivedSinceLastUpdate);
    }

    [Fact]
    public void Converts_ticks_using_the_host_supplied_tick_rate()
    {
        var clock = new ManualGameClock();
        var store = new InMemoryCombatTemporalStateStore();
        store.Register(CreateState(clock.Now, postureCurrent: 100m, impactDebt: 0m));
        var coordinator = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(120m));

        clock.Advance(SimulationDuration.FromTicks(60));
        var result = coordinator.ProcessElapsedTime();

        Assert.True(result.IsSuccess);
        Assert.Equal(89m, Assert.Single(store.GetActiveCombatants()).Resources.Posture.Current);
    }

    [Fact]
    public void Reports_revision_conflicts_without_discarding_the_unprocessed_interval()
    {
        var clock = new ManualGameClock();
        var store = new ConflictOnceStore();
        var state = CreateState(clock.Now, postureCurrent: 100m, impactDebt: 0m);
        store.Register(state);
        var coordinator = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));
        clock.Advance(SimulationDuration.FromTicks(60));

        var first = coordinator.ProcessElapsedTime();

        Assert.True(first.IsSuccess);
        Assert.Contains(state.EntityId, first.Value.RevisionConflicts);
        Assert.Equal(0, first.Value.ProcessedCombatants);
        Assert.Equal(SimulationInstant.Zero, Assert.Single(store.GetActiveCombatants()).LastProcessedAt);

        var second = coordinator.ProcessElapsedTime();

        Assert.True(second.IsSuccess);
        Assert.Equal(1, second.Value.ProcessedCombatants);
        Assert.Equal(78m, Assert.Single(store.GetActiveCombatants()).Resources.Posture.Current);
    }

    [Fact]
    public void Combat_impact_state_consumer_records_pressure_in_the_temporal_store()
    {
        var clock = new ManualGameClock();
        var store = new InMemoryCombatTemporalStateStore();
        var state = CreateState(clock.Now, postureCurrent: 100m, impactDebt: 0m);
        store.Register(state);
        var impact = new CombatImpactResult(
            state.Resources,
            vitalityDamageApplied: 0m,
            vitalityDamageOverflow: 0m,
            posturePressureApplied: 12m,
            vitalityBarsDepleted: 0);
        var contract = new CombatantStateUpdatedConsumerContract(
            state.EntityId,
            CombatantRole.Player,
            state.Resources,
            ImpactDebt: 0.25m,
            MuertebenditaEligible: false,
            impact);

        new CombatantCombatStateConsumer(store).Consume(contract);

        var updated = Assert.Single(store.GetActiveCombatants());
        Assert.Equal(0.25m, updated.ImpactDebt);
        Assert.True(updated.PressureReceivedSinceLastUpdate);
    }

    [Fact]
    public void Rejects_a_logical_clock_that_moves_backwards()
    {
        var clock = new ManualGameClock();
        var store = new InMemoryCombatTemporalStateStore();
        store.Register(CreateState(clock.Now, postureCurrent: 100m, impactDebt: 0m));
        var coordinator = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));

        clock.Advance(SimulationDuration.FromTicks(60));
        Assert.True(coordinator.ProcessElapsedTime().IsSuccess);
        clock.Reset();

        var result = coordinator.ProcessElapsedTime();

        Assert.True(result.IsFailure);
        Assert.Equal("combat.temporal.clock_moved_backwards", result.Error!.Code);
    }

    private static CombatTemporalState CreateState(
        SimulationInstant now,
        decimal postureCurrent,
        decimal impactDebt)
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var resourceStatistics = new DerivedStatisticsContractFactory().Create(snapshot).Resources;
        var resources = new CombatantResourceState(
            new VitalityTrack([
                new ResourcePool(new ResourceId("vitality"), 5_000m, 5_000m)
            ]),
            new ResourcePool(new ResourceId("posture"), postureCurrent, 275m));

        return new CombatTemporalState(
            EntityId.New(),
            resources,
            resourceStatistics,
            impactDebt,
            debtCapacity: 100m,
            debtDecayTimeSeconds: 2m,
            lastProcessedAt: now);
    }

    private sealed class ConflictOnceStore : ICombatTemporalStateStore
    {
        private readonly InMemoryCombatTemporalStateStore _inner = new();
        private bool _conflict = true;

        public SimulationInstant CurrentInstant => _inner.CurrentInstant;
        public void SetCurrentInstant(SimulationInstant instant) => _inner.SetCurrentInstant(instant);
        public IReadOnlyList<CombatTemporalState> GetAllCombatants() => _inner.GetAllCombatants();
        public bool TryGet(EntityId entityId, out CombatTemporalState? state) => _inner.TryGet(entityId, out state);
        public void SetActive(EntityId entityId, bool isActive, SimulationInstant currentInstant) =>
            _inner.SetActive(entityId, isActive, currentInstant);
        public IReadOnlyList<CombatTemporalState> GetActiveCombatants() => _inner.GetActiveCombatants();
        public void Register(CombatTemporalState state) => _inner.Register(state);
        public void Update(EntityId entityId, CombatantResourceState resources, decimal impactDebt) =>
            _inner.Update(entityId, resources, impactDebt);
        public void RecordImpact(EntityId entityId, CombatantResourceState resources, decimal impactDebt, decimal posturePressureApplied) =>
            _inner.RecordImpact(entityId, resources, impactDebt, posturePressureApplied);

        public bool CommitImpactBatch(
            Guid impactId,
            IReadOnlyList<CombatantImpactStateMutation> mutations,
            CombatImpactResolutionResult resolution) =>
            _inner.CommitImpactBatch(impactId, mutations, resolution);
        public IReadOnlyList<CombatImpactOutboxEntry> GetPendingImpactOutbox() =>
            _inner.GetPendingImpactOutbox();
        public bool MarkImpactOutboxDelivered(Guid impactId) =>
            _inner.MarkImpactOutboxDelivered(impactId);

        public bool TryCommit(CombatTemporalState expectedState, CombatTemporalState updatedState)
        {
            if (_conflict)
            {
                _conflict = false;
                return false;
            }

            return _inner.TryCommit(expectedState, updatedState);
        }
    }
}
