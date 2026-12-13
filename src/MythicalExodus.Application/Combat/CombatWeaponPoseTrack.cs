using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Combat;

/// <summary>Exact authored weapon pose at an elapsed logical action tick.</summary>
public sealed record CombatWeaponPoseKeyframe
{
    public CombatWeaponPoseKeyframe(int elapsedTick, CombatWeaponPose pose)
        : this(elapsedTick, pose, null, null)
    {
    }

    /// <summary>
    /// Creates a pose sample with optional authored edge and point axes.
    /// Null means that the asset did not author that orientation; no fallback is inferred.
    /// </summary>
    public CombatWeaponPoseKeyframe(
        int elapsedTick,
        CombatWeaponPose pose,
        CombatVector3? edgeDirection,
        CombatVector3? pointAxis)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedTick);
        ElapsedTick = elapsedTick;
        Pose = pose ?? throw new ArgumentNullException(nameof(pose));
        EdgeDirection = edgeDirection;
        PointAxis = pointAxis;
    }

    public int ElapsedTick { get; }
    public CombatWeaponPose Pose { get; }
    public CombatVector3? EdgeDirection { get; }
    public CombatVector3? PointAxis { get; }
}

/// <summary>
/// Discrete, exact-tick pose track for one action definition. No interpolation,
/// extrapolation, or fallback pose is performed when a sample is missing.
/// </summary>
public sealed class CombatWeaponPoseTrack
{
    private readonly CombatWeaponPoseKeyframe[] _keyframes;

    public CombatWeaponPoseTrack(ActionId actionId, IEnumerable<CombatWeaponPoseKeyframe> keyframes)
    {
        if (!actionId.IsValid)
            throw new ArgumentException("A valid action identifier is required.", nameof(actionId));
        ArgumentNullException.ThrowIfNull(keyframes);
        _keyframes = keyframes.ToArray();
        if (_keyframes.Length == 0)
            throw new ArgumentException("A weapon pose track must contain at least one explicit sample.", nameof(keyframes));
        if (_keyframes.Any(keyframe => keyframe is null))
            throw new ArgumentException("Weapon pose keyframes cannot contain null entries.", nameof(keyframes));
        for (var index = 1; index < _keyframes.Length; index++)
        {
            if (_keyframes[index].ElapsedTick <= _keyframes[index - 1].ElapsedTick)
                throw new ArgumentException("Weapon pose keyframes must be strictly increasing.", nameof(keyframes));
        }

        ActionId = actionId;
        Keyframes = Array.AsReadOnly(_keyframes);
    }

    public ActionId ActionId { get; }
    public IReadOnlyList<CombatWeaponPoseKeyframe> Keyframes { get; }

    public bool TryGetPose(int elapsedTick, out CombatWeaponPose? pose)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedTick);
        var low = 0;
        var high = _keyframes.Length - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            var keyframe = _keyframes[middle];
            if (keyframe.ElapsedTick == elapsedTick)
            {
                pose = keyframe.Pose;
                return true;
            }

            if (keyframe.ElapsedTick < elapsedTick)
                low = middle + 1;
            else
                high = middle - 1;
        }

        pose = null;
        return false;
    }

    public bool TryGetKeyframe(int elapsedTick, out CombatWeaponPoseKeyframe? keyframe)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedTick);
        var low = 0;
        var high = _keyframes.Length - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            var candidate = _keyframes[middle];
            if (candidate.ElapsedTick == elapsedTick)
            {
                keyframe = candidate;
                return true;
            }

            if (candidate.ElapsedTick < elapsedTick)
                low = middle + 1;
            else
                high = middle - 1;
        }

        keyframe = null;
        return false;
    }
}
