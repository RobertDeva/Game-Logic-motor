using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatCapsuleMovementResponseResolverTests
{
    [Fact]
    public void Resolve_stops_at_contact_and_projects_remaining_motion_onto_surface()
    {
        var hit = new CombatCapsuleBoxSweepHit(
            0.5m,
            CombatVector3.Zero,
            new CombatVector3(-1m, 0m, 0m),
            0m,
            false);

        var result = CombatCapsuleMovementResponseResolver.Resolve(
            new CombatVector3(4m, 2m, 0m),
            hit);

        Assert.Equal(new CombatVector3(2m, 2m, 0m), result.AppliedDisplacement);
        Assert.Equal(new CombatVector3(0m, 2m, 0m), result.RemainingDisplacement);
        Assert.Equal(new CombatVector3(-1m, 0m, 0m), result.BlockingNormal);
        Assert.Equal(0.5m, result.ContactTimeFraction);
        Assert.False(result.StartedOverlapping);
    }

    [Fact]
    public void Resolve_preserves_motion_away_from_the_surface()
    {
        var hit = new CombatCapsuleBoxSweepHit(
            0.25m,
            CombatVector3.Zero,
            new CombatVector3(-1m, 0m, 0m),
            0m,
            false);

        var requested = new CombatVector3(-4m, 2m, 0m);
        var result = CombatCapsuleMovementResponseResolver.Resolve(requested, hit);

        Assert.Equal(requested, result.AppliedDisplacement);
        Assert.Equal(new CombatVector3(-3m, 1.5m, 0m), result.RemainingDisplacement);
    }

    [Fact]
    public void Resolve_removes_only_inward_component_when_starting_overlapped()
    {
        var hit = new CombatCapsuleBoxSweepHit(
            0m,
            CombatVector3.Zero,
            new CombatVector3(-1m, 0m, 0m),
            0.2m,
            true);

        var result = CombatCapsuleMovementResponseResolver.Resolve(
            new CombatVector3(3m, 2m, 0m),
            hit);

        Assert.Equal(new CombatVector3(0m, 2m, 0m), result.AppliedDisplacement);
        Assert.Equal(new CombatVector3(0m, 2m, 0m), result.RemainingDisplacement);
        Assert.True(result.StartedOverlapping);
    }

    [Fact]
    public void Resolve_rejects_null_hit()
    {
        Assert.Throws<ArgumentNullException>(() =>
            CombatCapsuleMovementResponseResolver.Resolve(CombatVector3.Zero, null!));
    }
}