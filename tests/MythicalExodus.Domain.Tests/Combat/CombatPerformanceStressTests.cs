using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using Xunit;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatPerformanceStressTests
{
    [Theory]
    [InlineData(100, 120)]
    [InlineData(1_000, 60)]
    [InlineData(5_000, 10)]
    public void SpatialSimulationMaintainsEveryCombatantAcrossSustainedHighLoad(
        int combatantCount,
        int tickCount)
    {
        var simulation = new CombatSpatialSimulation();

        for (var index = 0; index < combatantCount; index++)
        {
            simulation.Register(new CombatantSpatialState(
                EntityId.New(),
                new CombatVector3(index, 0m, index % 113),
                CombatFacing.Forward,
                CombatVector3.Zero));
        }

        for (var tick = 1; tick <= tickCount; tick++)
            simulation.AdvanceOneTick(tick, Array.Empty<CombatScheduledActionSnapshot>());

        var snapshot = simulation.Snapshot();

        Assert.Equal(tickCount, simulation.CurrentTick);
        Assert.Equal(combatantCount, snapshot.Count);
        Assert.Equal(combatantCount, snapshot.Select(state => state.CombatantId).Distinct().Count());
    }

    [Fact]
    public void GeometryQueryEvaluatesHighCardinalityShapePairsWithoutLosingDeterministicResults()
    {
        const int shapeCount = 256;
        var spheres = Enumerable.Range(0, shapeCount)
            .Select(_ => new CombatSphere(CombatVector3.Zero, 1m))
            .ToArray();
        var capsules = Enumerable.Range(0, shapeCount)
            .Select(_ => new CombatCapsule(
                new CombatVector3(0m, -0.5m, 0m),
                new CombatVector3(0m, 0.5m, 0m),
                0.75m))
            .ToArray();

        var intersections = 0;
        foreach (var sphere in spheres)
        foreach (var capsule in capsules)
        {
            if (CombatGeometryQuery.Intersects(sphere, capsule))
                intersections++;
        }

        Assert.Equal(shapeCount * shapeCount, intersections);
    }
}
