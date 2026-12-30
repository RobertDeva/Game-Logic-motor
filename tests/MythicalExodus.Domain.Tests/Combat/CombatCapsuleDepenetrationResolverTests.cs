using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatCapsuleDepenetrationResolverTests
{
    [Fact]
    public void Resolve_moves_capsule_out_of_a_single_flat_face_overlap()
    {
        var capsule = PointCapsule(new CombatVector3(0.75m, 0.5m, 0.5m), 0.5m);
        var wall = Box(
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(2m, 1m, 1m));

        var result = CombatCapsuleDepenetrationResolver.Resolve(capsule, new[] { wall });

        Assert.Equal(CombatCapsuleDepenetrationStatus.Resolved, result.Status);
        Assert.Equal(new CombatVector3(-0.251m, 0m, 0m), result.Correction);
        Assert.True(result.CandidatesTested > 0);
        AssertClear(Translate(capsule, result.Correction), new[] { wall });
    }

    [Fact]
    public void Resolve_uses_a_diagonal_candidate_for_two_overlapping_orthogonal_walls()
    {
        var capsule = PointCapsule(new CombatVector3(0.75m, 0.75m, 0.5m), 0.5m);
        var obstacles = new[]
        {
            Box(new CombatVector3(1m, -2m, -2m), new CombatVector3(2m, 2m, 2m)),
            Box(new CombatVector3(-2m, 1m, -2m), new CombatVector3(2m, 2m, 2m))
        };

        var result = CombatCapsuleDepenetrationResolver.Resolve(capsule, obstacles);

        Assert.Equal(CombatCapsuleDepenetrationStatus.Resolved, result.Status);
        Assert.True(result.Correction.X < 0m);
        Assert.True(result.Correction.Y < 0m);
        Assert.Equal(0m, result.Correction.Z);
        AssertClear(Translate(capsule, result.Correction), obstacles);
    }

    [Fact]
    public void Resolve_is_independent_of_obstacle_enumeration_order()
    {
        var capsule = PointCapsule(new CombatVector3(0.75m, 0.75m, 0.5m), 0.5m);
        var first = Box(new CombatVector3(1m, -2m, -2m), new CombatVector3(2m, 2m, 2m));
        var second = Box(new CombatVector3(-2m, 1m, -2m), new CombatVector3(2m, 2m, 2m));

        var forward = CombatCapsuleDepenetrationResolver.Resolve(capsule, new[] { first, second });
        var reverse = CombatCapsuleDepenetrationResolver.Resolve(capsule, new[] { second, first });

        Assert.Equal(forward.Status, reverse.Status);
        Assert.Equal(forward.Correction, reverse.Correction);
    }

    [Fact]
    public void Resolve_returns_already_separated_when_capsule_has_no_positive_penetration()
    {
        var capsule = PointCapsule(new CombatVector3(0.4m, 0.5m, 0.5m), 0.5m);
        var wall = Box(
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(2m, 1m, 1m));

        var result = CombatCapsuleDepenetrationResolver.Resolve(capsule, new[] { wall });

        Assert.Equal(CombatCapsuleDepenetrationStatus.AlreadySeparated, result.Status);
        Assert.Equal(CombatVector3.Zero, result.Correction);
        Assert.Equal(0, result.CandidatesTested);
    }

    [Fact]
    public void Resolve_fails_explicitly_when_opposing_obstacles_leave_no_valid_candidate()
    {
        var capsule = PointCapsule(new CombatVector3(0.5m, 0.5m, 0.5m), 0.5m);
        var obstacles = new[]
        {
            Box(new CombatVector3(-2m, -2m, -2m), new CombatVector3(0.4m, 2m, 2m)),
            Box(new CombatVector3(0.6m, -2m, -2m), new CombatVector3(2m, 2m, 2m))
        };

        var result = CombatCapsuleDepenetrationResolver.Resolve(capsule, obstacles);

        Assert.Equal(CombatCapsuleDepenetrationStatus.NoValidatedCandidate, result.Status);
        Assert.Equal(CombatVector3.Zero, result.Correction);
        Assert.True(result.CandidatesTested > 0);
    }

    [Fact]
    public void Resolve_respects_the_candidate_search_limit()
    {
        var capsule = PointCapsule(new CombatVector3(0.75m, 0.75m, 0.5m), 0.5m);
        var obstacles = new[]
        {
            Box(new CombatVector3(1m, -2m, -2m), new CombatVector3(2m, 2m, 2m)),
            Box(new CombatVector3(-2m, 1m, -2m), new CombatVector3(2m, 2m, 2m))
        };

        var result = CombatCapsuleDepenetrationResolver.Resolve(
            capsule, obstacles, maximumCandidates: 1);

        Assert.Equal(CombatCapsuleDepenetrationStatus.NoValidatedCandidate, result.Status);
        Assert.Equal(1, result.CandidatesTested);
        Assert.Equal(CombatVector3.Zero, result.Correction);
    }

    [Fact]
    public void Resolve_rejects_invalid_arguments()
    {
        var capsule = PointCapsule(CombatVector3.Zero);

        Assert.Throws<ArgumentNullException>(() =>
            CombatCapsuleDepenetrationResolver.Resolve(null!, Array.Empty<CombatAxisAlignedBox>()));
        Assert.Throws<ArgumentNullException>(() =>
            CombatCapsuleDepenetrationResolver.Resolve(capsule, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CombatCapsuleDepenetrationResolver.Resolve(capsule, Array.Empty<CombatAxisAlignedBox>(), 0m));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CombatCapsuleDepenetrationResolver.Resolve(capsule, Array.Empty<CombatAxisAlignedBox>(), maximumCandidates: 0));
        Assert.Throws<ArgumentException>(() =>
            CombatCapsuleDepenetrationResolver.Resolve(capsule, new CombatAxisAlignedBox[] { null! }));
    }

    private static CombatCapsule PointCapsule(CombatVector3 center, decimal radius = 0.5m) =>
        new(center, center, radius);

    private static CombatAxisAlignedBox Box(CombatVector3 minimum, CombatVector3 maximum) =>
        new(minimum, maximum);

    private static CombatCapsule Translate(CombatCapsule capsule, CombatVector3 displacement) =>
        new(capsule.Start + displacement, capsule.End + displacement, capsule.Radius);

    private static void AssertClear(
        CombatCapsule capsule,
        IEnumerable<CombatAxisAlignedBox> obstacles)
    {
        foreach (var obstacle in obstacles)
        {
            var hit = CombatCapsuleBoxSweepQuery.Sweep(capsule, CombatVector3.Zero, obstacle);
            Assert.True(hit is null || hit.PenetrationDepth == 0m);
        }
    }
}
