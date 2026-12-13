using BenchmarkDotNet.Attributes;
using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Performance;

[MemoryDiagnoser]
public class GeometryBenchmarks
{
    private CombatSphere[] _spheres = [];
    private CombatCapsule[] _capsules = [];

    [Params(1, 8, 32)]
    public int ShapeCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _spheres = Enumerable.Range(0, ShapeCount)
            .Select(index => new CombatSphere(
                new CombatVector3(index / 4m, 0m, index / 8m), 0.75m))
            .ToArray();
        _capsules = Enumerable.Range(0, ShapeCount)
            .Select(index => new CombatCapsule(
                new CombatVector3(index / 4m, -0.5m, index / 8m),
                new CombatVector3(index / 4m, 0.5m, index / 8m),
                0.5m))
            .ToArray();
    }

    [Benchmark]
    public int EvaluateAllShapePairs()
    {
        var intersections = 0;
        foreach (var sphere in _spheres)
        foreach (var capsule in _capsules)
        {
            if (CombatGeometryQuery.Intersects(sphere, capsule))
                intersections++;
        }

        return intersections;
    }
}
