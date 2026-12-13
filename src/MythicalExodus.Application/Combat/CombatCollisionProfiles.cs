using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Combat;

/// <summary>One explicitly authored local-space sphere.</summary>
public sealed record CombatLocalSphere : ICombatLocalCollisionShape
{
    public CombatLocalSphere(CombatVector3 center, decimal radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radius);
        Center = center;
        Radius = radius;
    }

    public CombatVector3 Center { get; }
    public decimal Radius { get; }
}

/// <summary>One explicitly authored local-space capsule.</summary>
public sealed record CombatLocalCapsule : ICombatLocalCollisionShape
{
    public CombatLocalCapsule(CombatVector3 start, CombatVector3 end, decimal radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radius);
        Start = start;
        End = end;
        Radius = radius;
    }

    public CombatVector3 Start { get; }
    public CombatVector3 End { get; }
    public decimal Radius { get; }
}

/// <summary>Marker for authored collision shapes expressed relative to a combatant's facing.</summary>
public interface ICombatLocalCollisionShape
{
}

/// <summary>
/// Immutable collision profile. Empty profiles are valid and deliberately produce no contacts.
/// Every shape and dimension must be authored by game content; there are no defaults.
/// </summary>
public sealed class CombatCollisionProfile
{
    private readonly ICombatLocalCollisionShape[] _shapes;

    public CombatCollisionProfile(IEnumerable<ICombatLocalCollisionShape> shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        _shapes = shapes.ToArray();
        if (_shapes.Any(shape => shape is null))
            throw new ArgumentException("Collision profiles cannot contain null shapes.", nameof(shapes));
        if (_shapes.Any(shape => shape is not CombatLocalSphere and not CombatLocalCapsule))
            throw new ArgumentException("The profile contains an unsupported local collision shape.", nameof(shapes));

        Shapes = Array.AsReadOnly(_shapes);
    }

    public IReadOnlyList<ICombatLocalCollisionShape> Shapes { get; }

    public IReadOnlyList<ICombatCollisionShape> ToWorldShapes(CombatantSpatialState spatialState)
    {
        ArgumentNullException.ThrowIfNull(spatialState);
        return Array.AsReadOnly(_shapes.Select(shape => Transform(shape, spatialState)).ToArray());
    }

    private static ICombatCollisionShape Transform(
        ICombatLocalCollisionShape shape,
        CombatantSpatialState state) =>
        shape switch
        {
            CombatLocalSphere sphere => new CombatSphere(
                TransformPoint(sphere.Center, state), sphere.Radius),
            CombatLocalCapsule capsule => new CombatCapsule(
                TransformPoint(capsule.Start, state),
                TransformPoint(capsule.End, state),
                capsule.Radius),
            _ => throw new ArgumentException("Unsupported local collision shape type.", nameof(shape))
        };

    private static CombatVector3 TransformPoint(CombatVector3 local, CombatantSpatialState state) =>
        new(
            state.Position.X + (state.Facing.RightX * local.X) + (state.Facing.ForwardX * local.Z),
            state.Position.Y + local.Y,
            state.Position.Z + (state.Facing.RightZ * local.X) + (state.Facing.ForwardZ * local.Z));
}
