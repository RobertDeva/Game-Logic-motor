using BenchmarkDotNet.Attributes;
using MythicalExodus.Application.Calculations;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Performance;

/// <summary>
/// Measures allocations and post-GC retained memory for an acknowledged in-memory batch.
/// The committed-ID ledger intentionally remains populated for the lifetime
/// of each measured store; pending outbox entries must be removed by ACK.
/// </summary>
[MemoryDiagnoser]
public class ImpactOutboxLifecycleBenchmarks
{
    [Params(1_000, 10_000)]
    public int ImpactCount { get; set; }

    [Benchmark]
    public int CommitAndAcknowledgeBatch()
    {
        var store = CreateAcknowledgedBatch();
        return store.GetPendingImpactOutbox().Count;
    }

    /// <summary>
    /// Diagnostic measurement of live managed memory retained by the store after
    /// all outbox entries have been acknowledged and a full collection has run.
    /// This includes the intentionally retained committed-ID idempotency ledger.
    /// </summary>
    [Benchmark]
    [InvocationCount(1)]
    [UnrollFactor(1)]
    public long RetainedManagedBytesAfterAcknowledgement()
    {
        ForceFullCollection();
        var baselineBytes = GC.GetTotalMemory(forceFullCollection: true);

        var store = CreateAcknowledgedBatch();

        ForceFullCollection();
        var retainedBytes = GC.GetTotalMemory(forceFullCollection: true);
        GC.KeepAlive(store);

        if (store.GetPendingImpactOutbox().Count != 0)
            throw new InvalidOperationException("Acknowledged entries remain in the outbox.");

        return Math.Max(0L, retainedBytes - baselineBytes);
    }

    private InMemoryCombatTemporalStateStore CreateAcknowledgedBatch()
    {
        var store = new InMemoryCombatTemporalStateStore();
        var resolution = CreateResolution();
        var mutations = Array.Empty<CombatantImpactStateMutation>();

        for (var index = 0; index < ImpactCount; index++)
        {
            if (!store.CommitImpactBatch(Guid.NewGuid(), mutations, resolution))
                throw new InvalidOperationException("An impact batch could not be committed.");
        }

        var dispatcher = new CombatImpactOutboxDispatcher(
            store,
            NoOpEligibilitySink.Instance,
            NoOpAcknowledgingEventSink.Instance);

        var delivered = dispatcher.DispatchPending();
        if (delivered != ImpactCount)
            throw new InvalidOperationException("The outbox did not deliver the complete batch.");

        return store;
    }

    private static void ForceFullCollection()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    private static CombatImpactResolutionResult CreateResolution()
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var statistics = new DerivedStatisticsContractFactory()
            .Create(new DerivedStatisticsCalculator().Calculate(attributes)).Resources;
        var resources = new CombatantResourceState(
            new VitalityTrack([new ResourcePool(new ResourceId("benchmark-vitality"), 100m, 100m)]),
            new ResourcePool(new ResourceId("benchmark-posture"), 0m, 100m));
        var offense = new OffensiveDamageCalculationResult([
            new OffensiveDamageComponentResult("benchmark", 1m, 1m, 1m, 1m, 1m, 1m, 1m, 1m)
        ]);
        var impact = new CombatImpactResult(resources, 0m, 0m, 25m, 0, EntityId.New());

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

    private sealed class NoOpEligibilitySink : IMuertebenditaEligibilitySink
    {
        public static NoOpEligibilitySink Instance { get; } = new();
        public void SetEligible(EntityId entityId, bool isEligible) { }
    }

    private sealed class NoOpAcknowledgingEventSink :
        ICombatImpactEventSink,
        ICombatImpactEventAcknowledgementSink
    {
        public static NoOpAcknowledgingEventSink Instance { get; } = new();
        public void Publish(Guid impactId, CombatImpactResolutionResult impact) { }
        public void Acknowledge(Guid impactId) { }
    }
}
