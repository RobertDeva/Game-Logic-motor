using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Combat.WeaponArts;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Weapon pose relative to the wielder's upright local frame.
/// Axes form a right-handed orthonormal basis; no animation is inferred.
/// </summary>
public sealed record CombatWeaponPose
{
    private const decimal Tolerance = 0.0001m;

    public CombatWeaponPose(CombatVector3 origin, CombatVector3 right, CombatVector3 up, CombatVector3 forward)
    {
        if (!IsUnit(right) || !IsUnit(up) || !IsUnit(forward) ||
            Math.Abs(Dot(right, up)) > Tolerance ||
            Math.Abs(Dot(right, forward)) > Tolerance ||
            Math.Abs(Dot(up, forward)) > Tolerance ||
            Math.Abs(Dot(Cross(right, up), forward) - 1m) > Tolerance)
            throw new ArgumentException("Weapon pose axes must form a right-handed orthonormal basis.");

        Origin = origin;
        Right = right;
        Up = up;
        Forward = forward;
    }

    public CombatVector3 Origin { get; }
    public CombatVector3 Right { get; }
    public CombatVector3 Up { get; }
    public CombatVector3 Forward { get; }

    public CombatVector3 TransformPoint(CombatVector3 localPoint) =>
        Origin + (Right * localPoint.X) + (Up * localPoint.Y) + (Forward * localPoint.Z);

    /// <summary>Transforms this wielder-local pose into world space using the authoritative actor snapshot.</summary>
    public CombatWeaponPose ToWorldPose(CombatantSpatialState wielder)
    {
        ArgumentNullException.ThrowIfNull(wielder);
        return new CombatWeaponPose(
            TransformActorLocalPoint(Origin, wielder),
            TransformActorLocalDirection(Right, wielder),
            TransformActorLocalDirection(Up, wielder),
            TransformActorLocalDirection(Forward, wielder));
    }

    private static CombatVector3 TransformActorLocalPoint(CombatVector3 local, CombatantSpatialState actor) =>
        actor.Position + TransformActorLocalDirection(local, actor);

    private static CombatVector3 TransformActorLocalDirection(CombatVector3 local, CombatantSpatialState actor) =>
        new(
            (actor.Facing.RightX * local.X) + (actor.Facing.ForwardX * local.Z),
            local.Y,
            (actor.Facing.RightZ * local.X) + (actor.Facing.ForwardZ * local.Z));

    private static bool IsUnit(CombatVector3 value) => Math.Abs(Dot(value, value) - 1m) <= Tolerance;
    private static decimal Dot(CombatVector3 a, CombatVector3 b) =>
        (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
    private static CombatVector3 Cross(CombatVector3 a, CombatVector3 b) =>
        new((a.Y * b.Z) - (a.Z * b.Y), (a.Z * b.X) - (a.X * b.Z), (a.X * b.Y) - (a.Y * b.X));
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

    /// <summary>
    /// Selects only the physical weapon components named by an authored movement collision profile.
    /// Body-control movements are intentionally rejected because they require body/control geometry,
    /// not a weapon collision profile.
    /// </summary>
    public static CombatWeaponCollisionProfile ForMovement(
        WeaponGeometryDefinition geometry,
        WeaponArtMovement movement)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(movement);

        var componentIds = movement.CollisionProfile switch
        {
            "blade" => new[] { "blade" },
            "tip" => new[] { "point" },
            "weapon" or "weapon-tip" or "weapon-control" or "blade-weapon" =>
                new[] { "blade", "point", "guard", "pommel" },
            "blade-tip" or "blade-or-tip" => new[] { "blade", "point" },
            "guard-blade" => new[] { "guard", "blade" },
            "pommel" => new[] { "pommel" },
            "body-control" => throw new NotSupportedException(
                $"Movement '{movement.Id}' requires body/control geometry, not weapon geometry."),
            _ => throw new NotSupportedException(
                $"Collision profile '{movement.CollisionProfile}' is not mapped to authored weapon components.")
        };

        var complete = FromGeometry(geometry);
        var selected = complete.Parts
            .Where(part => componentIds.Contains(part.Id, StringComparer.Ordinal))
            .ToArray();
        return new CombatWeaponCollisionProfile(
            selected, geometry.SubstepsPerTick, geometry.SubstepThresholdMeters);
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
