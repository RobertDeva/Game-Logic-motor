namespace MythicalExodus.Domain.Combat;

/// <summary>World-space collision geometry. Dimensions are authored content, never inferred.</summary>
public interface ICombatCollisionShape
{
}

/// <summary>Sphere defined by its center and a strictly positive radius.</summary>
public sealed record CombatSphere : ICombatCollisionShape
{
    public CombatSphere(CombatVector3 center, decimal radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radius);
        Center = center;
        Radius = radius;
    }

    public CombatVector3 Center { get; }
    public decimal Radius { get; }
}

/// <summary>
/// Capsule defined by its two world-space segment endpoints and a strictly positive radius.
/// A zero-length segment is valid and behaves as a sphere.
/// </summary>
public sealed record CombatCapsule : ICombatCollisionShape
{
    public CombatCapsule(CombatVector3 start, CombatVector3 end, decimal radius)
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

/// <summary>
/// Deterministic inclusive intersection tests for authored world-space shapes.
/// Calculations use decimal arithmetic; no engine physics or binary floating point is involved.
/// </summary>
public static class CombatGeometryQuery
{
    public static bool Intersects(ICombatCollisionShape first, ICombatCollisionShape second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        return (first, second) switch
        {
            (CombatSphere a, CombatSphere b) =>
                DistanceSquared(a.Center, b.Center) <= Square(a.Radius + b.Radius),
            (CombatSphere sphere, CombatCapsule capsule) => SphereCapsule(sphere, capsule),
            (CombatCapsule capsule, CombatSphere sphere) => SphereCapsule(sphere, capsule),
            (CombatCapsule a, CombatCapsule b) =>
                SegmentDistanceSquared(a.Start, a.End, b.Start, b.End) <= Square(a.Radius + b.Radius),
            _ => throw new ArgumentException("Unsupported combat collision shape type.")
        };
    }

    /// <summary>
    /// Tests a sphere moving linearly from start to end against a stationary shape.
    /// The swept volume is exactly represented as a capsule with the supplied radius.
    /// </summary>
    public static bool SweptSphereIntersects(
        CombatVector3 start,
        CombatVector3 end,
        decimal radius,
        ICombatCollisionShape target) =>
        Intersects(new CombatCapsule(start, end, radius), target);

    private static bool SphereCapsule(CombatSphere sphere, CombatCapsule capsule)
    {
        var closest = ClosestPointOnSegment(sphere.Center, capsule.Start, capsule.End);
        return DistanceSquared(sphere.Center, closest) <= Square(sphere.Radius + capsule.Radius);
    }

    private static CombatVector3 ClosestPointOnSegment(
        CombatVector3 point,
        CombatVector3 start,
        CombatVector3 end)
    {
        var segment = end - start;
        var lengthSquared = Dot(segment, segment);
        if (lengthSquared == 0m)
            return start;

        var amount = Dot(point - start, segment) / lengthSquared;
        amount = Math.Clamp(amount, 0m, 1m);
        return start + (segment * amount);
    }

    private static decimal SegmentDistanceSquared(
        CombatVector3 p1,
        CombatVector3 q1,
        CombatVector3 p2,
        CombatVector3 q2)
    {
        // Closest points between two finite segments, including degenerate segments.
        var d1 = q1 - p1;
        var d2 = q2 - p2;
        var r = p1 - p2;
        var a = Dot(d1, d1);
        var e = Dot(d2, d2);
        var f = Dot(d2, r);
        decimal s;
        decimal t;

        if (a == 0m && e == 0m)
            return DistanceSquared(p1, p2);

        if (a == 0m)
        {
            s = 0m;
            t = Math.Clamp(f / e, 0m, 1m);
        }
        else
        {
            var c = Dot(d1, r);
            if (e == 0m)
            {
                t = 0m;
                s = Math.Clamp(-c / a, 0m, 1m);
            }
            else
            {
                var b = Dot(d1, d2);
                var denominator = (a * e) - (b * b);
                s = denominator == 0m ? 0m : Math.Clamp(((b * f) - (c * e)) / denominator, 0m, 1m);
                t = ((b * s) + f) / e;

                if (t < 0m)
                {
                    t = 0m;
                    s = Math.Clamp(-c / a, 0m, 1m);
                }
                else if (t > 1m)
                {
                    t = 1m;
                    s = Math.Clamp((b - c) / a, 0m, 1m);
                }
            }
        }

        var closestFirst = p1 + (d1 * s);
        var closestSecond = p2 + (d2 * t);
        return DistanceSquared(closestFirst, closestSecond);
    }

    private static decimal DistanceSquared(CombatVector3 first, CombatVector3 second) =>
        Dot(first - second, first - second);

    private static decimal Dot(CombatVector3 first, CombatVector3 second) =>
        (first.X * second.X) + (first.Y * second.Y) + (first.Z * second.Z);

    private static decimal Square(decimal value) => value * value;
}
