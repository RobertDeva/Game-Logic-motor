using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Combat.WeaponArts;

namespace MythicalExodus.Application.Combat;

/// <summary>Application transform from a wielder-local weapon pose to authoritative world space.</summary>
public static class CombatWeaponPoseTransformExtensions
{
    public static CombatWeaponPose ToWorldPose(
        this CombatWeaponPose localPose,
        CombatantSpatialState wielder)
    {
        ArgumentNullException.ThrowIfNull(localPose);
        ArgumentNullException.ThrowIfNull(wielder);
        return new CombatWeaponPose(
            TransformActorLocalPoint(localPose.Origin, wielder),
            TransformActorLocalDirection(localPose.Right, wielder),
            TransformActorLocalDirection(localPose.Up, wielder),
            TransformActorLocalDirection(localPose.Forward, wielder));
    }

    private static CombatVector3 TransformActorLocalPoint(
        CombatVector3 local,
        CombatantSpatialState actor) =>
        actor.Position + TransformActorLocalDirection(local, actor);

    private static CombatVector3 TransformActorLocalDirection(
        CombatVector3 local,
        CombatantSpatialState actor) =>
        new(
            (actor.Facing.RightX * local.X) + (actor.Facing.ForwardX * local.Z),
            local.Y,
            (actor.Facing.RightZ * local.X) + (actor.Facing.ForwardZ * local.Z));
}

/// <summary>A named authored weapon component.</summary>
public sealed record CombatWeaponCollisionPart
{
    public CombatWeaponCollisionPart(string id, ICombatLocalCollisionShape shape)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(shape);
        if (shape is not CombatLocalSphere and not CombatLocalCapsule)
            throw new ArgumentException("Unsupported weapon collision shape.", nameof(shape));
        Id = id.Trim();
        Shape = shape;
    }
    public string Id { get; }
    public ICombatLocalCollisionShape Shape { get; }
}

/// <summary>Immutable weapon geometry expressed in the weapon's own local frame.</summary>
public sealed class CombatWeaponCollisionProfile
{
    private readonly CombatWeaponCollisionPart[] _parts;

    public CombatWeaponCollisionProfile(
        IEnumerable<CombatWeaponCollisionPart> parts,
        int substepsPerTick,
        decimal substepThresholdMeters)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(substepsPerTick);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(substepThresholdMeters);
        _parts = parts.ToArray();
        if (_parts.Any(part => part is null))
            throw new ArgumentException("Weapon collision profiles cannot contain null parts.", nameof(parts));
        if (_parts.Select(part => part.Id).Distinct(StringComparer.Ordinal).Count() != _parts.Length)
            throw new ArgumentException("Weapon collision part IDs must be unique.", nameof(parts));
        Parts = Array.AsReadOnly(_parts);
        SubstepsPerTick = substepsPerTick;
        SubstepThresholdMeters = substepThresholdMeters;
    }

    public IReadOnlyList<CombatWeaponCollisionPart> Parts { get; }
    public int SubstepsPerTick { get; }
    public decimal SubstepThresholdMeters { get; }

    /// <summary>Local origin is guard center; blade extends +Z and grip extends -Z.</summary>
    public static CombatWeaponCollisionProfile FromGeometry(WeaponGeometryDefinition geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        var halfGuardWidth = geometry.GuardWidth / 2m;
        return new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalCapsule(
                CombatVector3.Zero, new CombatVector3(0m, 0m, geometry.BladeLength), geometry.BladeSweepRadius)),
            new CombatWeaponCollisionPart("point", new CombatLocalSphere(
                new CombatVector3(0m, 0m, geometry.BladeLength), geometry.PointRadius)),
            new CombatWeaponCollisionPart("guard", new CombatLocalCapsule(
                new CombatVector3(-halfGuardWidth, 0m, 0m),
                new CombatVector3(halfGuardWidth, 0m, 0m), geometry.GuardRadius)),
            new CombatWeaponCollisionPart("pommel", new CombatLocalSphere(
                new CombatVector3(0m, 0m, -geometry.GripLength), geometry.PommelRadius))
        ], geometry.SubstepsPerTick, geometry.SubstepThresholdMeters);
    }

    public IReadOnlyList<ICombatCollisionShape> ToWorldShapes(
        CombatWeaponPose wielderLocalPose,
        CombatantSpatialState wielder)
    {
        ArgumentNullException.ThrowIfNull(wielderLocalPose);
        ArgumentNullException.ThrowIfNull(wielder);
        var worldPose = wielderLocalPose.ToWorldPose(wielder);
        return Array.AsReadOnly(_parts.Select(part => Transform(part.Shape, worldPose)).ToArray());
    }

    private static ICombatCollisionShape Transform(ICombatLocalCollisionShape shape, CombatWeaponPose worldPose) =>
        shape switch
        {
            CombatLocalSphere sphere => new CombatSphere(worldPose.TransformPoint(sphere.Center), sphere.Radius),
            CombatLocalCapsule capsule => new CombatCapsule(
                worldPose.TransformPoint(capsule.Start), worldPose.TransformPoint(capsule.End), capsule.Radius),
            _ => throw new ArgumentException("Unsupported weapon collision shape.", nameof(shape))
        };
}
