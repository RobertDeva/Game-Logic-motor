using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatGeometryQueryTests
{
    [Fact]
    public void Sphere_intersection_includes_exact_edge_contact()
    {
        var first = new CombatSphere(new CombatVector3(0m, 0m, 0m), 1m);
        var touching = new CombatSphere(new CombatVector3(2m, 0m, 0m), 1m);
        Assert.True(CombatGeometryQuery.Intersects(first, touching));
    }

    [Fact]
    public void Separated_spheres_do_not_intersect()
    {
        var first = new CombatSphere(CombatVector3.Zero, 1m);
        var separated = new CombatSphere(new CombatVector3(2.01m, 0m, 0m), 1m);
        Assert.False(CombatGeometryQuery.Intersects(first, separated));
    }

    [Fact]
    public void Sphere_intersects_capsule_at_its_side_and_endpoint()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(0m, 0m, -2m),
            new CombatVector3(0m, 0m, 2m), 0.5m);
        Assert.True(CombatGeometryQuery.Intersects(
            new CombatSphere(new CombatVector3(0.75m, 0m, 0m), 0.25m), capsule));
        Assert.True(CombatGeometryQuery.Intersects(
            new CombatSphere(new CombatVector3(0m, 0m, 2.75m), 0.25m), capsule));
    }

    [Fact]
    public void Parallel_capsules_intersect_when_their_radii_touch()
    {
        var first = new CombatCapsule(
            new CombatVector3(0m, 0m, 0m), new CombatVector3(0m, 0m, 4m), 0.5m);
        var second = new CombatCapsule(
            new CombatVector3(1m, 0m, 0m), new CombatVector3(1m, 0m, 4m), 0.5m);
        Assert.True(CombatGeometryQuery.Intersects(first, second));
    }

    [Fact]
    public void Crossing_capsules_intersect()
    {
        var first = new CombatCapsule(
            new CombatVector3(-2m, 0m, 0m), new CombatVector3(2m, 0m, 0m), 0.1m);
        var second = new CombatCapsule(
            new CombatVector3(0m, 0m, -2m), new CombatVector3(0m, 0m, 2m), 0.1m);
        Assert.True(CombatGeometryQuery.Intersects(first, second));
    }

    [Fact]
    public void Swept_sphere_detects_intermediate_contact()
    {
        var target = new CombatSphere(new CombatVector3(0m, 0m, 0m), 0.25m);
        Assert.True(CombatGeometryQuery.SweptSphereIntersects(
            new CombatVector3(-3m, 0m, 0m),
            new CombatVector3(3m, 0m, 0m),
            0.25m,
            target));
    }

    [Fact]
    public void Swept_sphere_does_not_hit_geometry_outside_its_path()
    {
        var target = new CombatSphere(new CombatVector3(0m, 2m, 0m), 0.25m);
        Assert.False(CombatGeometryQuery.SweptSphereIntersects(
            new CombatVector3(-3m, 0m, 0m),
            new CombatVector3(3m, 0m, 0m),
            0.25m,
            target));
    }

    [Fact]
    public void Zero_length_capsule_behaves_as_sphere()
    {
        var capsule = new CombatCapsule(CombatVector3.Zero, CombatVector3.Zero, 1m);
        var sphere = new CombatSphere(new CombatVector3(2m, 0m, 0m), 1m);
        Assert.True(CombatGeometryQuery.Intersects(capsule, sphere));
    }

    [Fact]
    public void Collision_shapes_reject_non_positive_dimensions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CombatSphere(CombatVector3.Zero, 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new CombatCapsule(CombatVector3.Zero, CombatVector3.Zero, -1m));
    }

    [Fact]
    public void Query_rejects_null_shapes()
    {
        Assert.Throws<ArgumentNullException>(() =>
            CombatGeometryQuery.Intersects(null!, new CombatSphere(CombatVector3.Zero, 1m)));
    }
}
