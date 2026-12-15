using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Time;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatSimulationStepCoordinatorTests
{
    [Fact]
    public void Processes_all_impacts_before_temporal_recovery_at_the_current_instant()
    {
        var clock = new ManualGameClock();
        var store = new InMemoryCombatTemporalStateStore();
        var state = CreateState(clock.Now);
        store.Register(state);
        var temporal = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));
        var step = new CombatSimulationStepCoordinator(temporal);
        clock.Advance(SimulationDuration.FromTicks(60));

        var result = step.ProcessCurrentInstant(() =>
        {
            Assert.Equal(60, clock.Now.Tick);
            var beforeTemporal = Assert.Single(store.GetActiveCombatants());
            Assert.Equal(SimulationInstant.Zero, beforeTemporal.LastProcessedAt);

            var impactedResources = state.Resources.TrySetPostureValue(110m);
            Assert.True(impactedResources.IsSuccess);
            store.RecordImpact(
                state.EntityId,
                impactedResources.Value,
                impactDebt: 0.8m,
                posturePressureApplied: 10m);

            return Result<string>.Success("impact-batch-60");
        });

        Assert.True(result.IsSuccess);
        Assert.Equal("impact-batch-60", result.Value.ImpactBatch);
        Assert.Equal(1, result.Value.TemporalProcessing.ProcessedCombatants);

        var updated = Assert.Single(store.GetActiveCombatants());
        Assert.Equal(107.8m, updated.Resources.Posture.Current);
        Assert.Equal(clock.Now, updated.LastProcessedAt);
        Assert.False(updated.PressureReceivedSinceLastUpdate);
    }

    [Fact]
    public void Failed_impact_batch_does_not_advance_temporal_state()
    {
        var clock = new ManualGameClock();
        var store = new InMemoryCombatTemporalStateStore();
        var state = CreateState(clock.Now);
        store.Register(state);
        var temporal = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));
        var step = new CombatSimulationStepCoordinator(temporal);
        clock.Advance(SimulationDuration.FromTicks(60));

        var result = step.ProcessCurrentInstant<string>(() =>
            Result<string>.Failure(new GameError("combat.impact.batch_failed", "The impact batch was rejected.")));

        Assert.True(result.IsFailure);
        Assert.Equal("combat.impact.batch_failed", result.Error!.Code);
        var unchanged = Assert.Single(store.GetActiveCombatants());
        Assert.Equal(SimulationInstant.Zero, unchanged.LastProcessedAt);
        Assert.Equal(100m, unchanged.Resources.Posture.Current);
    }

    [Fact]
    public void Rejects_a_missing_impact_batch_callback()
    {
        var clock = new ManualGameClock();
        var store = new InMemoryCombatTemporalStateStore();
        var temporal = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));
        var step = new CombatSimulationStepCoordinator(temporal);

        Assert.Throws<ArgumentNullException>(() => step.ProcessCurrentInstant<string>(null!));
    }

    [Fact]
    public void Temporal_retry_does_not_replay_the_impact_batch()
    {
        var clock = new ManualGameClock();
        var store = new ConflictOnceStore();
        var state = CreateState(clock.Now);
        store.Register(state);
        var temporal = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));
        var step = new CombatSimulationStepCoordinator(temporal);
        clock.Advance(SimulationDuration.FromTicks(60));
        var batchCalls = 0;

        var first = step.ProcessCurrentInstant(() =>
        {
            batchCalls++;
            return Result<string>.Success("impact-batch");
        });

        Assert.True(first.IsSuccess);
        Assert.Contains(state.EntityId, first.Value.TemporalProcessing.RevisionConflicts);
        Assert.Equal(0, first.Value.TemporalProcessing.ProcessedCombatants);

        var retry = step.RetryTemporalPhase();

        Assert.True(retry.IsSuccess);
        Assert.Equal(1, retry.Value.ProcessedCombatants);
        Assert.Equal(1, batchCalls);
        Assert.Equal(78m, Assert.Single(store.GetActiveCombatants()).Resources.Posture.Current);
    }

    [Fact]
    public void Reentering_the_same_instant_retries_temporal_work_without_replaying_impacts()
    {
        var clock = new ManualGameClock();
        var store = new ConflictOnceStore();
        var state = CreateState(clock.Now);
        store.Register(state);
        var temporal = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));
        var step = new CombatSimulationStepCoordinator(temporal);
        clock.Advance(SimulationDuration.FromTicks(60));
        var batchCalls = 0;

        var first = step.ProcessCurrentInstant(() =>
        {
            batchCalls++;
            return Result<string>.Success("impact-batch");
        });

        Assert.True(first.IsSuccess);
        Assert.True(step.HasPendingTemporalPhase);
        Assert.Contains(state.EntityId, first.Value.TemporalProcessing.RevisionConflicts);

        var resumed = step.ProcessCurrentInstant(() =>
        {
            batchCalls++;
            return Result<string>.Failure(new GameError("test.batch_replayed", "The impact batch must not run twice."));
        });

        Assert.True(resumed.IsSuccess);
        Assert.Equal("impact-batch", resumed.Value.ImpactBatch);
        Assert.Equal(1, batchCalls);
        Assert.False(step.HasPendingTemporalPhase);
        Assert.Equal(1, resumed.Value.TemporalProcessing.ProcessedCombatants);
    }

    [Fact]
    public void Pending_temporal_phase_blocks_processing_a_later_logical_instant()
    {
        var clock = new ManualGameClock();
        var store = new ConflictOnceStore();
        store.Register(CreateState(clock.Now));
        var temporal = new CombatTemporalCoordinator(clock, store, new CombatTemporalSettings(60m));
        var step = new CombatSimulationStepCoordinator(temporal);
        clock.Advance(SimulationDuration.FromTicks(60));

        var first = step.ProcessCurrentInstant(() => Result<string>.Success("impact-batch"));
        Assert.True(first.IsSuccess);
        Assert.True(step.HasPendingTemporalPhase);

        clock.Advance(SimulationDuration.FromTicks(1));
        var later = step.ProcessCurrentInstant(() => Result<string>.Success("must-not-run"));

        Assert.True(later.IsFailure);
        Assert.Equal("combat.step.pending_temporal_phase", later.Error!.Code);
        Assert.True(step.HasPendingTemporalPhase);
    }

    private static CombatTemporalState CreateState(SimulationInstant now)
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var statistics = new DerivedStatisticsContractFactory().Create(snapshot).Resources;
        var resources = new CombatantResourceState(
            new VitalityTrack([
                new ResourcePool(new ResourceId("vitality"), 5_000m, 5_000m)
            ]),
            new ResourcePool(new ResourceId("posture"), 100m, 275m));

        return new CombatTemporalState(
            EntityId.New(),
            resources,
            statistics,
            impactDebt: 0m,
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
