using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Time;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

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
}
