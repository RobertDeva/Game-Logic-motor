using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatCapsuleMovementContactManifoldResolverTests
{
    [Fact]
    public void Projection_removes_both_inward_components_at_an_orthogonal_corner()
    {
        var result = CombatCapsuleMovementContactManifoldResolver.ProjectOntoFeasibleContactCone(
            new CombatVector3(3m, 4m, 2m),
            new[]
            {
                new CombatVector3(-1m, 0m, 0m),
                new CombatVector3(0m, -1m, 0m)
            });

        Assert.Equal(new CombatVector3(0m, 0m, 2m), result);
    }

    [Fact]
    public void Projection_is_independent_of_contact_order_and_duplicate_normals()
    {
        var first = CombatCapsuleMovementContactManifoldResolver.ProjectOntoFeasibleContactCone(
            new CombatVector3(3m, 4m, 2m),
            new[]
            {
                new CombatVector3(-1m, 0m, 0m),
                new CombatVector3(0m, -1m, 0m)
            });

        var second = CombatCapsuleMovementContactManifoldResolver.ProjectOntoFeasibleContactCone(
            new CombatVector3(3m, 4m, 2m),
            new[]
            {
                new CombatVector3(0m, -2m, 0m),
                new CombatVector3(-3m, 0m, 0m),
                new CombatVector3(-1m, 0m, 0m)
            });

        Assert.Equal(first, second);
    }

    [Fact]
    public void Projection_preserves_motion_away_from_every_contact_plane()
    {
        var requested = new CombatVector3(-3m, -4m, 2m);

        var result = CombatCapsuleMovementContactManifoldResolver.ProjectOntoFeasibleContactCone(
            requested,
            new[]
            {
                new CombatVector3(-1m, 0m, 0m),
                new CombatVector3(0m, -1m, 0m)
            });

        Assert.Equal(requested, result);
    }

    [Fact]
    public void Projection_handles_a_three_plane_corner()
    {
        var result = CombatCapsuleMovementContactManifoldResolver.ProjectOntoFeasibleContactCone(
            new CombatVector3(3m, 4m, 5m),
            new[]
            {
                new CombatVector3(-1m, 0m, 0m),
                new CombatVector3(0m, -1m, 0m),
                new CombatVector3(0m, 0m, -1m)
            });

        Assert.Equal(CombatVector3.Zero, result);
    }

    [Fact]
    public void Projection_returns_requested_motion_when_there_are_no_contacts()
    {
        var requested = new CombatVector3(1m, -2m, 3m);

        var result = CombatCapsuleMovementContactManifoldResolver.ProjectOntoFeasibleContactCone(
            requested,
            Array.Empty<CombatVector3>());

        Assert.Equal(requested, result);
    }

    [Fact]
    public void Projection_rejects_a_zero_contact_normal()
    {
        Assert.Throws<ArgumentException>(() =>
            CombatCapsuleMovementContactManifoldResolver.ProjectOntoFeasibleContactCone(
                CombatVector3.Zero,
                new[] { CombatVector3.Zero }));
    }

    [Fact]
    public void Projection_rejects_null_normals()
    {
        Assert.Throws<ArgumentNullException>(() =>
            CombatCapsuleMovementContactManifoldResolver.ProjectOntoFeasibleContactCone(
                CombatVector3.Zero,
                null!));
    }
}
