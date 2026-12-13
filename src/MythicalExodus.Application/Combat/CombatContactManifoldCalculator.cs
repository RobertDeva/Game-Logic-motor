using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Geometric contact manifold for two intersecting sphere/capsule volumes.
/// The normal points from the first shape toward the second; it is null only
/// when the centerline points coincide and geometry alone cannot define it.
/// </summary>
public sealed record CombatContactManifold(
    CombatVector3 Point,
    CombatVector3? Normal,
    decimal PenetrationDepth,
    decimal CenterlineDistance)
{
    /// <summary>Non-overlap gap between the two volume surfaces, zero while touching or penetrating.</summary>
    public decimal SeparationDistanceMeters { get; init; }
    public decimal FirstShapeParameter { get; init; }
    public decimal SecondShapeParameter { get; init; }
}

/// <summary>
/// Calculates a deterministic contact point, normal and penetration from the
/// closest points of the two authored centerline segments. This is geometric
/// data only; it does not decide damage, armor, or defensive outcomes.
/// </summary>
public static class CombatContactManifoldCalculator
{
    public static CombatContactManifold Calculate(
        ICombatCollisionShape first,
        ICombatCollisionShape second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var (a0, a1, radiusA) = Segment(first);
        var (b0, b1, radiusB) = Segment(second);
        var closest = ClosestPoints(a0, a1, b0, b1);
        var closestA = closest.First;
        var closestB = closest.Second;
        var delta = closestB - closestA;
        var distanceSquared = Dot(delta, delta);
        var distance = Sqrt(distanceSquared);
        CombatVector3? normal = distance == 0m ? null : new CombatVector3(
            delta.X / distance, delta.Y / distance, delta.Z / distance);
        var pointA = normal.HasValue ? closestA + (normal.Value * radiusA) : closestA;
        var pointB = normal.HasValue ? closestB - (normal.Value * radiusB) : closestB;
        var point = (pointA + pointB) * 0.5m;
        return new CombatContactManifold(
            point,
            normal,
            Math.Max(0m, radiusA + radiusB - distance),
            distance)
        {
            SeparationDistanceMeters = Math.Max(0m, distance - radiusA - radiusB),
            FirstShapeParameter = closest.FirstParameter,
            SecondShapeParameter = closest.SecondParameter
        };
    }


    public static CombatVector3 GetLocalCenterlinePoint(
        ICombatLocalCollisionShape shape,
        decimal segmentParameter)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (segmentParameter < 0m || segmentParameter > 1m)
            throw new ArgumentOutOfRangeException(nameof(segmentParameter));
        return shape switch
        {
            CombatLocalSphere sphere => sphere.Center,
            CombatLocalCapsule capsule =>
                capsule.Start + ((capsule.End - capsule.Start) * segmentParameter),
            _ => throw new ArgumentException("Unsupported local collision shape.", nameof(shape))
        };
    }

    private static (CombatVector3 Start, CombatVector3 End, decimal Radius) Segment(
        ICombatCollisionShape shape) =>
        shape switch
        {
            CombatSphere sphere => (sphere.Center, sphere.Center, sphere.Radius),
            CombatCapsule capsule => (capsule.Start, capsule.End, capsule.Radius),
            _ => throw new ArgumentException("Unsupported collision shape.", nameof(shape))
        };

    private static (CombatVector3 First, CombatVector3 Second, decimal FirstParameter, decimal SecondParameter) ClosestPoints(
        CombatVector3 p1, CombatVector3 q1, CombatVector3 p2, CombatVector3 q2)
    {
        var d1 = q1 - p1;
        var d2 = q2 - p2;
        var r = p1 - p2;
        var a = Dot(d1, d1);
        var e = Dot(d2, d2);
        var f = Dot(d2, r);
        decimal s;
        decimal t;
        if (a == 0m && e == 0m)
            return (p1, p2, 0m, 0m);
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
        return (p1 + (d1 * s), p2 + (d2 * t), s, t);
    }

    private static decimal Dot(CombatVector3 a, CombatVector3 b) =>
        (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

    private static decimal Sqrt(decimal value)
    {
        if (value < 0m)
            throw new ArgumentOutOfRangeException(nameof(value));
        if (value == 0m)
            return 0m;
        var estimate = value >= 1m ? value : 1m;
        for (var iteration = 0; iteration < 64; iteration++)
        {
            var next = (estimate + (value / estimate)) / 2m;
            if (next == estimate)
                return estimate;
            estimate = next;
        }
        return estimate;
    }
}
