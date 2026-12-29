using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatCapsuleBoxSweepQueryTests
{
    private static readonly CombatAxisAlignedBox UnitBox = new(
        new CombatVector3(0m, 0m, 0m),
        new CombatVector3(1m, 1m, 1m));

    [Fact]
    public void Sweep_finds_first_contact_against_a_flat_face_without_tunneling()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(-2m, 0.5m, 0.5m),
            new CombatVector3(-2m, 0.5m, 0.5m),
            0.5m);

        var hit = CombatCapsuleBoxSweepQuery.Sweep(
            capsule, new CombatVector3(4m, 0m, 0m), UnitBox);

        Assert.NotNull(hit);
        Assert.Equal(0.375m, hit.TimeFraction);
        Assert.Equal(new CombatVector3(-1m, 0m, 0m), hit.Normal);
        Assert.Equal(new CombatVector3(0m, 0.5m, 0.5m), hit.Point);
        Assert.False(hit.StartedOverlapping);
        Assert.Equal(0m, hit.PenetrationDepth);
    }


    [Fact]
    public void Sweep_handles_a_non_degenerate_capsule_centerline()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(-2m, 0.25m, 0.5m),
            new CombatVector3(-2m, 0.75m, 0.5m),
            0.5m);

        var hit = CombatCapsuleBoxSweepQuery.Sweep(
            capsule, new CombatVector3(4m, 0m, 0m), UnitBox);

        Assert.NotNull(hit);
        Assert.Equal(0.375m, hit.TimeFraction);
        Assert.Equal(new CombatVector3(-1m, 0m, 0m), hit.Normal);
        Assert.False(hit.StartedOverlapping);
    }

    [Fact]
    public void Sweep_reports_a_diagonal_normal_at_a_rounded_corner()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(-2m, -2m, 0.5m),
            new CombatVector3(-2m, -2m, 0.5m),
            2m);

        var hit = CombatCapsuleBoxSweepQuery.Sweep(
            capsule, new CombatVector3(2m, 2m, 0m), UnitBox);

        Assert.NotNull(hit);
        Assert.InRange(hit.TimeFraction, 0.29m, 0.30m);
        Assert.True(hit.Normal.X < 0m);
        Assert.True(hit.Normal.Y < 0m);
        Assert.Equal(0m, hit.Normal.Z);
        Assert.InRange(hit.Normal.X, -0.708m, -0.706m);
        Assert.InRange(hit.Normal.Y, -0.708m, -0.706m);
    }

    [Fact]
    public void Sweep_detects_contact_at_an_edge()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(-2m, 0.5m, -1m),
            new CombatVector3(-2m, 0.5m, -1m),
            1m);

        var hit = CombatCapsuleBoxSweepQuery.Sweep(
            capsule, new CombatVector3(3m, 0m, 0m), UnitBox);

        Assert.NotNull(hit);
        Assert.InRange(hit.TimeFraction, 0.6666666666666666666666666m, 0.6666666666666666666666667m);
        Assert.Equal(0m, hit.Normal.X);
        Assert.Equal(0m, hit.Normal.Y);
        Assert.Equal(-1m, hit.Normal.Z);
        Assert.InRange(hit.Point.X, 0m, 0.000000000000000000000001m);
        Assert.Equal(0.5m, hit.Point.Y);
        Assert.Equal(0m, hit.Point.Z);
    }

    [Fact]
    public void Sweep_detects_vertex_contact_with_a_non_axis_aligned_normal()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(-2m, -2m, -2m),
            new CombatVector3(-2m, -2m, -2m),
            2m);

        var hit = CombatCapsuleBoxSweepQuery.Sweep(
            capsule, new CombatVector3(2m, 2m, 2m), UnitBox);

        Assert.NotNull(hit);
        Assert.True(hit.Normal.X < 0m);
        Assert.True(hit.Normal.Y < 0m);
        Assert.True(hit.Normal.Z < 0m);
        Assert.InRange(hit.Normal.X, -0.578m, -0.576m);
        Assert.InRange(hit.Normal.Y, -0.578m, -0.576m);
        Assert.InRange(hit.Normal.Z, -0.578m, -0.576m);
    }

    [Fact]
    public void Initial_overlap_returns_time_zero_and_a_stable_exit_normal()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(0.25m, 0.5m, 0.5m),
            new CombatVector3(0.25m, 0.5m, 0.5m),
            0.1m);

        var hit = CombatCapsuleBoxSweepQuery.Sweep(
            capsule, new CombatVector3(1m, 0m, 0m), UnitBox);

        Assert.NotNull(hit);
        Assert.Equal(0m, hit.TimeFraction);
        Assert.True(hit.StartedOverlapping);
        Assert.Equal(new CombatVector3(-1m, 0m, 0m), hit.Normal);
        Assert.Equal(0.35m, hit.PenetrationDepth);
    }

    [Fact]
    public void Initial_tangency_is_reported_as_contact_at_zero()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(-0.5m, 0.5m, 0.5m),
            new CombatVector3(-0.5m, 0.5m, 0.5m),
            0.5m);

        var hit = CombatCapsuleBoxSweepQuery.Sweep(
            capsule, new CombatVector3(0m, 0m, 2m), UnitBox);

        Assert.NotNull(hit);
        Assert.Equal(0m, hit.TimeFraction);
        Assert.True(hit.StartedOverlapping);
        Assert.Equal(new CombatVector3(-1m, 0m, 0m), hit.Normal);
        Assert.Equal(0m, hit.PenetrationDepth);
    }

    [Fact]
    public void Sweep_returns_null_when_the_capsule_path_misses_the_box()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(-2m, 3m, 0.5m),
            new CombatVector3(-2m, 3m, 0.5m),
            0.5m);

        var hit = CombatCapsuleBoxSweepQuery.Sweep(
            capsule, new CombatVector3(4m, 0m, 0m), UnitBox);

        Assert.Null(hit);
    }

    [Fact]
    public void Rounded_minkowski_corner_does_not_expand_to_a_false_positive_box_corner()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(-0.9m, -0.9m, 0.5m),
            new CombatVector3(-0.9m, -0.9m, 0.5m),
            1m);

        var hit = CombatCapsuleBoxSweepQuery.Sweep(capsule, CombatVector3.Zero, UnitBox);

        Assert.Null(hit);
    }

    [Fact]
    public void Zero_displacement_reports_only_an_existing_overlap()
    {
        var separated = new CombatCapsule(
            new CombatVector3(-2m, 0.5m, 0.5m),
            new CombatVector3(-2m, 0.5m, 0.5m),
            0.25m);
        var overlapping = new CombatCapsule(
            new CombatVector3(-0.25m, 0.5m, 0.5m),
            new CombatVector3(-0.25m, 0.5m, 0.5m),
            0.25m);

        Assert.Null(CombatCapsuleBoxSweepQuery.Sweep(separated, CombatVector3.Zero, UnitBox));
        Assert.NotNull(CombatCapsuleBoxSweepQuery.Sweep(overlapping, CombatVector3.Zero, UnitBox));
    }

    [Fact]
    public void Sweep_result_is_deterministic_for_identical_inputs()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(-2m, 0.5m, 0.5m),
            new CombatVector3(-2m, 0.5m, 0.5m),
            0.5m);
        var displacement = new CombatVector3(4m, 0m, 0m);

        var first = CombatCapsuleBoxSweepQuery.Sweep(capsule, displacement, UnitBox);
        var second = CombatCapsuleBoxSweepQuery.Sweep(capsule, displacement, UnitBox);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Box_requires_positive_extent_on_every_axis()
    {
        Assert.Throws<ArgumentException>(() => new CombatAxisAlignedBox(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 1m)));
    }

    [Fact]
    public void Sweep_rejects_null_arguments()
    {
        var capsule = new CombatCapsule(CombatVector3.Zero, CombatVector3.Zero, 1m);
        Assert.Throws<ArgumentNullException>(() =>
            CombatCapsuleBoxSweepQuery.Sweep(null!, CombatVector3.Zero, UnitBox));
        Assert.Throws<ArgumentNullException>(() =>
            CombatCapsuleBoxSweepQuery.Sweep(capsule, CombatVector3.Zero, null!));
    }
}
