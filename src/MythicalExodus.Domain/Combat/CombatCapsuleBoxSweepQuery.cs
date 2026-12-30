namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Axis-aligned world-space box. Bounds are inclusive and each dimension must have
/// strictly positive extent. This primitive is intended for environment collision,
/// not for authored weapon/body contact profiles.
/// </summary>
public sealed record CombatAxisAlignedBox
{
    public CombatAxisAlignedBox(CombatVector3 minimum, CombatVector3 maximum)
    {
        if (minimum.X >= maximum.X || minimum.Y >= maximum.Y || minimum.Z >= maximum.Z)
            throw new ArgumentException("An axis-aligned box requires positive extent on every axis.");

        Minimum = minimum;
        Maximum = maximum;
    }

    public CombatVector3 Minimum { get; }
    public CombatVector3 Maximum { get; }
}

/// <summary>
/// Geometric result for a translating capsule swept against a stationary box.
/// The normal points outward from the obstacle toward the capsule.
/// </summary>
public sealed record CombatCapsuleBoxSweepHit
{
    public CombatCapsuleBoxSweepHit(
        decimal timeFraction,
        CombatVector3 point,
        CombatVector3 normal,
        decimal penetrationDepth,
        bool startedOverlapping)
    {
        if (timeFraction < 0m || timeFraction > 1m)
            throw new ArgumentOutOfRangeException(nameof(timeFraction));
        ArgumentOutOfRangeException.ThrowIfNegative(penetrationDepth);
        if (normal == CombatVector3.Zero)
            throw new ArgumentException("A sweep hit must provide a non-zero contact normal.", nameof(normal));

        TimeFraction = timeFraction;
        Point = point;
        Normal = Normalize(normal);
        PenetrationDepth = penetrationDepth;
        StartedOverlapping = startedOverlapping;
    }

    /// <summary>Normalized time in the requested displacement, in the inclusive range [0, 1].</summary>
    public decimal TimeFraction { get; }

    /// <summary>Approximate world-space point on the obstacle/capsule contact boundary.</summary>
    public CombatVector3 Point { get; }

    /// <summary>Unit normal pointing from the obstacle toward the capsule.</summary>
    public CombatVector3 Normal { get; }

    /// <summary>Zero for a newly reached contact; positive only for an initial overlap.</summary>
    public decimal PenetrationDepth { get; }

    /// <summary>True when the capsule already intersected the obstacle at the start of the query.</summary>
    public bool StartedOverlapping { get; }

    private static CombatVector3 Normalize(CombatVector3 value)
    {
        var length = Sqrt(Dot(value, value));
        if (length == 0m)
            throw new ArgumentException("A zero vector cannot be normalized.", nameof(value));
        return new CombatVector3(value.X / length, value.Y / length, value.Z / length);
    }

    private static decimal Dot(CombatVector3 first, CombatVector3 second) =>
        (first.X * second.X) + (first.Y * second.Y) + (first.Z * second.Z);

    private static decimal Sqrt(decimal value)
    {
        if (value < 0m)
            throw new ArgumentOutOfRangeException(nameof(value));
        if (value == 0m)
            return 0m;

        var estimate = value >= 1m ? value : 1m;
        for (var iteration = 0; iteration < 96; iteration++)
        {
            var next = (estimate + (value / estimate)) / 2m;
            if (next == estimate)
                return estimate;
            estimate = next;
        }

        return estimate;
    }
}

/// <summary>
/// Pure deterministic sweep query for a capsule translated linearly against a
/// stationary axis-aligned box. Detection only: this type never changes movement.
///
/// The query minimizes the squared distance between the capsule centerline segment
/// and the box. The capsule radius is the Minkowski expansion radius; distance
/// evaluation uses the exact segment-to-AABB closest-point problem, preserving the
/// rounded corners of the expanded box instead of using a conservative expanded AABB.
///
/// The capsule keeps its orientation during this translational sweep. Rotational
/// motion, moving obstacles, depenetration policy and sliding are intentionally out
/// of scope.
/// </summary>
public static class CombatCapsuleBoxSweepQuery
{
    private const int MaximumSearchIterations = 96;

    private readonly record struct ClosestPair(
        CombatVector3 SegmentPoint,
        CombatVector3 BoxPoint,
        decimal SegmentParameter,
        decimal DistanceSquared);

    private readonly record struct FaceNormal(CombatVector3 Normal, CombatVector3 Point, decimal Distance);

    /// <summary>
    /// Returns the earliest contact to bounded decimal precision during the requested
    /// linear displacement, or null when the swept capsule misses the box.
    /// Initial touching counts as an initial overlap/contact at time zero.
    /// </summary>
    public static CombatCapsuleBoxSweepHit? Sweep(
        CombatCapsule capsule,
        CombatVector3 displacement,
        CombatAxisAlignedBox obstacle)
    {
        ArgumentNullException.ThrowIfNull(capsule);
        ArgumentNullException.ThrowIfNull(obstacle);

        var startPair = ClosestSegmentBox(capsule.Start, capsule.End, obstacle);
        if (IsWithinRadius(startPair, capsule.Radius))
            return CreateInitialOverlapHit(startPair, capsule.Radius, obstacle);

        if (displacement == CombatVector3.Zero)
            return null;

        decimal DistanceSquaredAt(decimal time)
        {
            var offset = displacement * time;
            return ClosestSegmentBox(capsule.Start + offset, capsule.End + offset, obstacle).DistanceSquared;
        }

        var minimumTime = FindMinimumTime(DistanceSquaredAt);
        var minimumOffset = displacement * minimumTime;
        var minimumPair = ClosestSegmentBox(capsule.Start + minimumOffset, capsule.End + minimumOffset, obstacle);
        if (!IsWithinRadius(minimumPair, capsule.Radius))
            return null;

        // The distance to a convex obstacle along a linear translation is convex.
        // Once a point inside the radius is found, bisection on [0, minimumTime]
        // deterministically locates the first boundary crossing.
        var outside = 0m;
        var inside = minimumTime;
        for (var iteration = 0; iteration < MaximumSearchIterations; iteration++)
        {
            var middle = (outside + inside) / 2m;
            if (middle == outside || middle == inside)
                break;

            var offset = displacement * middle;
            var pair = ClosestSegmentBox(capsule.Start + offset, capsule.End + offset, obstacle);
            if (IsWithinRadius(pair, capsule.Radius))
                inside = middle;
            else
                outside = middle;
        }

        var contactOffset = displacement * inside;
        var contactPair = ClosestSegmentBox(
            capsule.Start + contactOffset,
            capsule.End + contactOffset,
            obstacle);
        return CreateContactHit(contactPair, capsule.Radius, inside, obstacle);
    }

    private static CombatCapsuleBoxSweepHit CreateInitialOverlapHit(
        ClosestPair pair,
        decimal radius,
        CombatAxisAlignedBox obstacle)
    {
        var distance = Sqrt(pair.DistanceSquared);
        if (distance > 0m)
        {
            var normal = (pair.SegmentPoint - pair.BoxPoint) * (1m / distance);
            return new CombatCapsuleBoxSweepHit(
                0m,
                ContactPoint(pair.SegmentPoint, pair.BoxPoint, normal, radius),
                normal,
                Math.Max(0m, radius - distance),
                true);
        }

        // If the centerline is inside the box, the closest-point normal is undefined.
        // Select the nearest face in a stable X-, X+, Y-, Y+, Z-, Z+ order.
        var face = NearestFace(pair.SegmentPoint, obstacle);
        return new CombatCapsuleBoxSweepHit(
            0m,
            face.Point,
            face.Normal,
            radius + face.Distance,
            true);
    }

    private static CombatCapsuleBoxSweepHit CreateContactHit(
        ClosestPair pair,
        decimal radius,
        decimal time,
        CombatAxisAlignedBox obstacle)
    {
        var distance = Sqrt(pair.DistanceSquared);
        if (distance == 0m)
        {
            var face = NearestFace(pair.SegmentPoint, obstacle);
            return new CombatCapsuleBoxSweepHit(time, face.Point, face.Normal, 0m, false);
        }

        var normal = (pair.SegmentPoint - pair.BoxPoint) * (1m / distance);
        return new CombatCapsuleBoxSweepHit(
            time,
            ContactPoint(pair.SegmentPoint, pair.BoxPoint, normal, radius),
            normal,
            Math.Max(0m, radius - distance),
            false);
    }

    private static CombatVector3 ContactPoint(
        CombatVector3 segmentPoint,
        CombatVector3 boxPoint,
        CombatVector3 normal,
        decimal radius)
    {
        var capsuleSurfacePoint = segmentPoint - (normal * radius);
        return (boxPoint + capsuleSurfacePoint) * 0.5m;
    }

    private static decimal FindMinimumTime(Func<decimal, decimal> distanceSquaredAt)
    {
        var lower = 0m;
        var upper = 1m;
        for (var iteration = 0; iteration < MaximumSearchIterations; iteration++)
        {
            var first = (lower + lower + upper) / 3m;
            var second = (lower + upper + upper) / 3m;
            if (first == lower || second == upper || first >= second)
                break;

            if (distanceSquaredAt(first) < distanceSquaredAt(second))
                upper = second;
            else
                lower = first;
        }

        var candidates = new[] { 0m, 1m, lower, upper, (lower + upper) / 2m };
        var bestTime = candidates[0];
        var bestDistance = distanceSquaredAt(bestTime);
        foreach (var candidate in candidates.Skip(1))
        {
            var distance = distanceSquaredAt(candidate);
            if (distance < bestDistance || (distance == bestDistance && candidate > bestTime))
            {
                bestTime = candidate;
                bestDistance = distance;
            }
        }

        return bestTime;
    }

    private static ClosestPair ClosestSegmentBox(
        CombatVector3 start,
        CombatVector3 end,
        CombatAxisAlignedBox box)
    {
        var direction = end - start;
        var parameters = new List<decimal> { 0m, 1m };
        AddCrossingParameters(parameters, start.X, direction.X, box.Minimum.X, box.Maximum.X);
        AddCrossingParameters(parameters, start.Y, direction.Y, box.Minimum.Y, box.Maximum.Y);
        AddCrossingParameters(parameters, start.Z, direction.Z, box.Minimum.Z, box.Maximum.Z);
        parameters.Sort();

        var unique = new List<decimal>(parameters.Count);
        foreach (var parameter in parameters)
        {
            if (unique.Count == 0 || unique[^1] != parameter)
                unique.Add(parameter);
        }

        var best = EvaluateSegmentParameter(start, direction, box, 0m);
        foreach (var parameter in unique.Skip(1))
            Consider(EvaluateSegmentParameter(start, direction, box, parameter), ref best);

        for (var index = 1; index < unique.Count; index++)
        {
            var intervalStart = unique[index - 1];
            var intervalEnd = unique[index];
            if (intervalStart == intervalEnd)
                continue;

            var middle = (intervalStart + intervalEnd) / 2m;
            var sample = start + (direction * middle);
            decimal numerator = 0m;
            decimal denominator = 0m;
            AccumulateActiveAxis(sample.X, start.X, direction.X, box.Minimum.X, box.Maximum.X, ref numerator, ref denominator);
            AccumulateActiveAxis(sample.Y, start.Y, direction.Y, box.Minimum.Y, box.Maximum.Y, ref numerator, ref denominator);
            AccumulateActiveAxis(sample.Z, start.Z, direction.Z, box.Minimum.Z, box.Maximum.Z, ref numerator, ref denominator);

            if (denominator == 0m)
                continue;

            var optimum = Math.Clamp(-numerator / denominator, intervalStart, intervalEnd);
            Consider(EvaluateSegmentParameter(start, direction, box, optimum), ref best);
        }

        return best;
    }

    private static void AddCrossingParameters(
        ICollection<decimal> parameters,
        decimal origin,
        decimal direction,
        decimal minimum,
        decimal maximum)
    {
        if (direction == 0m)
            return;

        var toMinimum = (minimum - origin) / direction;
        var toMaximum = (maximum - origin) / direction;
        if (toMinimum > 0m && toMinimum < 1m)
            parameters.Add(toMinimum);
        if (toMaximum > 0m && toMaximum < 1m)
            parameters.Add(toMaximum);
    }

    private static void AccumulateActiveAxis(
        decimal sample,
        decimal origin,
        decimal direction,
        decimal minimum,
        decimal maximum,
        ref decimal numerator,
        ref decimal denominator)
    {
        decimal boundary;
        if (sample < minimum)
            boundary = minimum;
        else if (sample > maximum)
            boundary = maximum;
        else
            return;

        numerator += direction * (origin - boundary);
        denominator += direction * direction;
    }

    private static ClosestPair EvaluateSegmentParameter(
        CombatVector3 start,
        CombatVector3 direction,
        CombatAxisAlignedBox box,
        decimal parameter)
    {
        var segmentPoint = start + (direction * parameter);
        var boxPoint = ClampToBox(segmentPoint, box);
        var delta = segmentPoint - boxPoint;
        return new ClosestPair(segmentPoint, boxPoint, parameter, Dot(delta, delta));
    }

    private static void Consider(ClosestPair candidate, ref ClosestPair best)
    {
        if (candidate.DistanceSquared < best.DistanceSquared ||
            (candidate.DistanceSquared == best.DistanceSquared &&
             candidate.SegmentParameter < best.SegmentParameter))
            best = candidate;
    }

    private static bool IsWithinRadius(ClosestPair pair, decimal radius)
    {
        // Scale by the largest component before comparing squared lengths. A direct
        // sum can round away a tiny perpendicular component when another component
        // is exactly the radius (notably at a tangent AABB edge).
        var delta = pair.SegmentPoint - pair.BoxPoint;
        var absoluteX = Math.Abs(delta.X);
        var absoluteY = Math.Abs(delta.Y);
        var absoluteZ = Math.Abs(delta.Z);
        var largest = Math.Max(absoluteX, Math.Max(absoluteY, absoluteZ));

        if (largest > radius)
            return false;
        if (largest == 0m)
            return true;
        if (largest == radius)
        {
            // At the exact radius boundary, all orthogonal components must be zero.
            // A nonzero component smaller than the radius must not be rounded away.
            return (absoluteX == radius && absoluteY == 0m && absoluteZ == 0m) ||
                   (absoluteY == radius && absoluteX == 0m && absoluteZ == 0m) ||
                   (absoluteZ == radius && absoluteX == 0m && absoluteY == 0m);
        }

        var scaledX = delta.X / largest;
        var scaledY = delta.Y / largest;
        var scaledZ = delta.Z / largest;
        var scaledRadius = radius / largest;
        var scaledDistanceSquared =
            (scaledX * scaledX) + (scaledY * scaledY) + (scaledZ * scaledZ);
        return scaledDistanceSquared <= scaledRadius * scaledRadius;
    }

    private static CombatVector3 ClampToBox(CombatVector3 point, CombatAxisAlignedBox box) =>
        new(
            Math.Clamp(point.X, box.Minimum.X, box.Maximum.X),
            Math.Clamp(point.Y, box.Minimum.Y, box.Maximum.Y),
            Math.Clamp(point.Z, box.Minimum.Z, box.Maximum.Z));

    private static FaceNormal NearestFace(CombatVector3 point, CombatAxisAlignedBox box)
    {
        var faces = new[]
        {
            new FaceNormal(new CombatVector3(-1m, 0m, 0m), new CombatVector3(box.Minimum.X, point.Y, point.Z), point.X - box.Minimum.X),
            new FaceNormal(new CombatVector3(1m, 0m, 0m), new CombatVector3(box.Maximum.X, point.Y, point.Z), box.Maximum.X - point.X),
            new FaceNormal(new CombatVector3(0m, -1m, 0m), new CombatVector3(point.X, box.Minimum.Y, point.Z), point.Y - box.Minimum.Y),
            new FaceNormal(new CombatVector3(0m, 1m, 0m), new CombatVector3(point.X, box.Maximum.Y, point.Z), box.Maximum.Y - point.Y),
            new FaceNormal(new CombatVector3(0m, 0m, -1m), new CombatVector3(point.X, point.Y, box.Minimum.Z), point.Z - box.Minimum.Z),
            new FaceNormal(new CombatVector3(0m, 0m, 1m), new CombatVector3(point.X, point.Y, box.Maximum.Z), box.Maximum.Z - point.Z)
        };

        return faces.OrderBy(face => face.Distance).First();
    }

    private static decimal Dot(CombatVector3 first, CombatVector3 second) =>
        (first.X * second.X) + (first.Y * second.Y) + (first.Z * second.Z);

    private static decimal Square(decimal value) => value * value;

    private static decimal Sqrt(decimal value)
    {
        if (value < 0m)
            throw new ArgumentOutOfRangeException(nameof(value));
        if (value == 0m)
            return 0m;

        var estimate = value >= 1m ? value : 1m;
        for (var iteration = 0; iteration < MaximumSearchIterations; iteration++)
        {
            var next = (estimate + (value / estimate)) / 2m;
            if (next == estimate)
                return estimate;
            estimate = next;
        }

        return estimate;
    }
}
