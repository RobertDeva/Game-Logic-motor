using BenchmarkDotNet.Attributes;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Performance;

[MemoryDiagnoser]
public class SpatialSimulationBenchmarks
{
    private CombatSpatialSimulation _simulation = null!;
    private long _tick;

    [Params(100, 1_000, 10_000)]
    public int CombatantCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _simulation = new CombatSpatialSimulation();
        _tick = 0;
        for (var index = 0; index < CombatantCount; index++)
        {
            _simulation.Register(new CombatantSpatialState(
                EntityId.New(),
                new CombatVector3(index, 0m, index % 97),
                CombatFacing.Forward,
                CombatVector3.Zero));
        }
    }

    [Benchmark]
    public void AdvanceOneTick() =>
        _simulation.AdvanceOneTick(++_tick, Array.Empty<CombatScheduledActionSnapshot>());

    [Benchmark]
    public IReadOnlyList<CombatantSpatialState> Snapshot() =>
        _simulation.Snapshot();
}
