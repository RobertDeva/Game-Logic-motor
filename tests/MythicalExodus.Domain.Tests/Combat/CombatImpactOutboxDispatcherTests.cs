using MythicalExodus.Application.Calculations;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatImpactOutboxDispatcherTests
{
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
