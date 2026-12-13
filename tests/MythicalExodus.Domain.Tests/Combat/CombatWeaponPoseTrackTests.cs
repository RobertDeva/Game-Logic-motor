using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatWeaponPoseTrackTests
{
    [Fact]
    public void Track_returns_only_exact_authored_ticks_without_interpolation()
    {
        var actionId = new ActionId("longsword.oberhau");
        var first = new CombatWeaponPose(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m), new CombatVector3(0m, 0m, 1m));
        var later = new CombatWeaponPose(
            new CombatVector3(0.1m, 0.2m, 0.3m), new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m), new CombatVector3(0m, 0m, 1m));
        var track = new CombatWeaponPoseTrack(actionId, [
            new CombatWeaponPoseKeyframe(0, first),
            new CombatWeaponPoseKeyframe(3, later)
        ]);

        Assert.True(track.TryGetPose(0, out var atStart));
        Assert.Same(first, atStart);
        Assert.False(track.TryGetPose(1, out var missing));
        Assert.Null(missing);
        Assert.True(track.TryGetPose(3, out var atThree));
        Assert.Same(later, atThree);
        Assert.False(track.TryGetPose(4, out _));
    }

    [Fact]
    public void Track_rejects_empty_or_non_increasing_samples()
    {
        var actionId = new ActionId("longsword.oberhau");
        var pose = new CombatWeaponPose(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m), new CombatVector3(0m, 0m, 1m));

        Assert.Throws<ArgumentException>(() => new CombatWeaponPoseTrack(actionId, []));
        Assert.Throws<ArgumentException>(() => new CombatWeaponPoseTrack(actionId, [
            new CombatWeaponPoseKeyframe(2, pose),
            new CombatWeaponPoseKeyframe(2, pose)
        ]));
    }
}
