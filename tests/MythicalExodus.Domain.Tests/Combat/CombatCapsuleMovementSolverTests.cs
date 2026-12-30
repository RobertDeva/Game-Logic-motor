using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatCapsuleMovementSolverTests
{
    [Fact]
    public void Solve_projects_simultaneous_contacts_at_an_orthogonal_corner()
    {
        var capsule = PointCapsule(CombatVector3.Zero);
        var obstacles = new[]
        {
            Box(new CombatVector3(1m, -10m, -10m), new CombatVector3(2m, 10m, 10m)),
            Box(new CombatVector3(-10m, 1m, -10m), new CombatVector3(10m, 2m, 10m))
        };

        var result = CombatCapsuleMovementSolver.Solve(
            capsule,
            new CombatVector3(2m, 2m, 0m),
            obstacles);

        Assert.Equal(CombatCapsuleMovementSolveStatus.Completed, result.Status);
        Assert.Equal(new CombatVector3(0.5m, 0.5m, 0m), result.AppliedDisplacement);
        Assert.Equal(CombatVector3.Zero, result.RemainingDisplacement);
        Assert.Equal(1, result.ContactIterations);
        Assert.Equal(2, result.EncounteredNormals.Count);
    }

    [Fact]
    public void Solve_completes_when_first_contact_occurs_at_the_end_of_requested_motion()
    {
        var capsule = PointCapsule(CombatVector3.Zero);
        var wall = Box(
            new CombatVector3(1m, -10m, -10m),
            new CombatVector3(2m, 10m, 10m));

        var result = CombatCapsuleMovementSolver.Solve(
            capsule,
            new CombatVector3(0.5m, 0m, 0m),
            new[] { wall });

        Assert.Equal(CombatCapsuleMovementSolveStatus.Completed, result.Status);
        Assert.Equal(new CombatVector3(0.5m, 0m, 0m), result.AppliedDisplacement);
        Assert.Equal(CombatVector3.Zero, result.RemainingDisplacement);
        Assert.Equal(1, result.ContactIterations);
    }

    [Fact]
    public void Solve_continues_after_sliding_into_a_second_obstacle()
    {
        var capsule = PointCapsule(CombatVector3.Zero);
        var obstacles = new[]
        {
            Box(new CombatVector3(1m, -10m, -10m), new CombatVector3(2m, 10m, 10m)),
            Box(new CombatVector3(-10m, -10m, 1.5m), new CombatVector3(10m, 10m, 2.5m))
        };

        var result = CombatCapsuleMovementSolver.Solve(
            capsule,
            new CombatVector3(2m, 0m, 2m),
            obstacles);

        Assert.Equal(CombatCapsuleMovementSolveStatus.Completed, result.Status);
        Assert.Equal(new CombatVector3(0.5m, 0m, 1m), result.AppliedDisplacement);
        Assert.Equal(2, result.ContactIterations);
        Assert.Equal(2, result.EncounteredNormals.Count);
    }

    [Fact]
    public void Solve_does_not_loop_on_a_tangent_contact_when_moving_along_the_surface()
    {
        var capsule = PointCapsule(new CombatVector3(0.5m, 0m, 0m));
        var wall = Box(
            new CombatVector3(1m, -10m, -10m),
            new CombatVector3(2m, 10m, 10m));

        var result = CombatCapsuleMovementSolver.Solve(
            capsule,
            new CombatVector3(0m, 0m, 3m),
            new[] { wall });

        Assert.Equal(CombatCapsuleMovementSolveStatus.Completed, result.Status);
        Assert.Equal(new CombatVector3(0m, 0m, 3m), result.AppliedDisplacement);
        Assert.Equal(0, result.ContactIterations);
    }

    [Fact]
    public void Solve_allows_motion_away_from_an_initial_tangent_contact()
    {
        var capsule = PointCapsule(new CombatVector3(0.5m, 0m, 0m));
        var wall = Box(
            new CombatVector3(1m, -10m, -10m),
            new CombatVector3(2m, 10m, 10m));

        var result = CombatCapsuleMovementSolver.Solve(
            capsule,
            new CombatVector3(-2m, 0m, 0m),
            new[] { wall });

        Assert.Equal(CombatCapsuleMovementSolveStatus.Completed, result.Status);
        Assert.Equal(new CombatVector3(-2m, 0m, 0m), result.AppliedDisplacement);
        Assert.Equal(0, result.ContactIterations);
    }

    [Fact]
    public void Solve_reports_initial_penetration_without_inventing_depenetration()
    {
        var capsule = PointCapsule(new CombatVector3(1.25m, 0m, 0m), 0.5m);
        var wall = Box(
            new CombatVector3(1m, -10m, -10m),
            new CombatVector3(2m, 10m, 10m));

        var result = CombatCapsuleMovementSolver.Solve(
            capsule,
            new CombatVector3(1m, 0m, 0m),
            new[] { wall });

        Assert.Equal(
            CombatCapsuleMovementSolveStatus.InitialPenetrationRequiresDepenetration,
            result.Status);
        Assert.Equal(CombatVector3.Zero, result.AppliedDisplacement);
        Assert.Equal(new CombatVector3(1m, 0m, 0m), result.RemainingDisplacement);
    }

    [Fact]
    public void Solve_returns_requested_displacement_when_no_obstacles_are_present()
    {
        var requested = new CombatVector3(2m, -1m, 3m);

        var result = CombatCapsuleMovementSolver.Solve(
            PointCapsule(CombatVector3.Zero),
            requested,
            Array.Empty<CombatAxisAlignedBox>());

        Assert.Equal(CombatCapsuleMovementSolveStatus.Completed, result.Status);
        Assert.Equal(requested, result.AppliedDisplacement);
        Assert.Equal(CombatVector3.Zero, result.RemainingDisplacement);
    }

    [Fact]
    public void Solve_stops_safely_when_contact_iteration_limit_is_reached()
    {
        var capsule = PointCapsule(CombatVector3.Zero);
        var obstacles = new[]
        {
            Box(new CombatVector3(1m, -10m, -10m), new CombatVector3(2m, 10m, 10m)),
            Box(new CombatVector3(-10m, -10m, 1.5m), new CombatVector3(10m, 10m, 2.5m))
        };

        var result = CombatCapsuleMovementSolver.Solve(
            capsule,
            new CombatVector3(2m, 0m, 2m),
            obstacles,
            maximumContactIterations: 1);

        Assert.Equal(CombatCapsuleMovementSolveStatus.ContactIterationLimitReached, result.Status);
        Assert.Equal(new CombatVector3(0.5m, 0m, 0.5m), result.AppliedDisplacement);
        Assert.Equal(new CombatVector3(0m, 0m, 1.5m), result.RemainingDisplacement);
    }

    [Fact]
    public void Solve_rejects_invalid_arguments()
    {
        var capsule = PointCapsule(CombatVector3.Zero);

        Assert.Throws<ArgumentNullException>(() =>
            CombatCapsuleMovementSolver.Solve(null!, CombatVector3.Zero, Array.Empty<CombatAxisAlignedBox>()));
        Assert.Throws<ArgumentNullException>(() =>
            CombatCapsuleMovementSolver.Solve(capsule, CombatVector3.Zero, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CombatCapsuleMovementSolver.Solve(capsule, CombatVector3.Zero, Array.Empty<CombatAxisAlignedBox>(), 0));
        Assert.Throws<ArgumentException>(() =>
            CombatCapsuleMovementSolver.Solve(capsule, CombatVector3.Zero, new CombatAxisAlignedBox[] { null! }));
    }

    private static CombatCapsule PointCapsule(CombatVector3 center, decimal radius = 0.5m) =>
        new(center, center, radius);

    private static CombatAxisAlignedBox Box(CombatVector3 minimum, CombatVector3 maximum) =>
        new(minimum, maximum);
}
