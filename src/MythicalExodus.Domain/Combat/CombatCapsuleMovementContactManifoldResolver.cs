namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Projects a requested displacement onto the feasible movement cone formed by
/// simultaneous contact planes. Each supplied normal points outward from its obstacle.
/// The result never has an inward component against any supplied contact plane.
/// </summary>
public static class CombatCapsuleMovementContactManifoldResolver
{
    private readonly record struct Candidate(CombatVector3 Value, decimal DistanceSquared);

    /// <summary>
    /// Returns the closest displacement to <paramref name="requestedDisplacement"/>
    /// satisfying dot(displacement, normal) >= 0 for every contact normal.
    /// The projection is solved in three dimensions by enumerating independent active
    /// constraint sets of at most three planes. Input order and duplicate normals do
    /// not affect the result.
    /// </summary>
    public static CombatVector3 ProjectOntoFeasibleContactCone(
        CombatVector3 requestedDisplacement,
        IEnumerable<CombatVector3> blockingNormals)
    {
        ArgumentNullException.ThrowIfNull(blockingNormals);

        var normals = blockingNormals
            .Select(Normalize)
            .Distinct()
            .OrderBy(normal => normal.X)
            .ThenBy(normal => normal.Y)
            .ThenBy(normal => normal.Z)
            .ToArray();

        if (normals.Length == 0 || IsFeasible(requestedDisplacement, normals))
            return requestedDisplacement;

        var best = new Candidate(CombatVector3.Zero, Dot(requestedDisplacement, requestedDisplacement));

        for (var first = 0; first < normals.Length; first++)
        {
            ConsiderProjection(
                requestedDisplacement,
                normals,
                new[] { first },
                ref best);

            for (var second = first + 1; second < normals.Length; second++)
            {
                ConsiderProjection(
                    requestedDisplacement,
                    normals,
                    new[] { first, second },
                    ref best);

                for (var third = second + 1; third < normals.Length; third++)
                {
                    ConsiderProjection(
                        requestedDisplacement,
                        normals,
                        new[] { first, second, third },
                        ref best);
                }
            }
        }

        return best.Value;
    }

    private static void ConsiderProjection(
        CombatVector3 requested,
        IReadOnlyList<CombatVector3> normals,
        int[] activeIndices,
        ref Candidate best)
    {
        var count = activeIndices.Length;
        var activeNormals = activeIndices.Select(index => normals[index]).ToArray();
        var right = activeNormals.Select(normal => -Dot(normal, requested)).ToArray();
        var multipliers = SolveGramSystem(activeNormals, right);
        if (multipliers is null || multipliers.Any(value => value < 0m))
            return;

        var projected = requested;
        for (var index = 0; index < count; index++)
            projected += activeNormals[index] * multipliers[index];

        if (!IsFeasible(projected, normals))
            return;

        var difference = projected - requested;
        var distanceSquared = Dot(difference, difference);
        if (distanceSquared < best.DistanceSquared)
            best = new Candidate(projected, distanceSquared);
    }

    private static decimal[]? SolveGramSystem(
        IReadOnlyList<CombatVector3> normals,
        IReadOnlyList<decimal> right)
    {
        var count = normals.Count;
        if (count == 1)
            return new[] { right[0] };

        if (count == 2)
        {
            var cross = Dot(normals[0], normals[1]);
            var determinant = 1m - (cross * cross);
            if (determinant <= 0m)
                return null;

            return new[]
            {
                (right[0] - (cross * right[1])) / determinant,
                (right[1] - (cross * right[0])) / determinant
            };
        }

        var a = Dot(normals[0], normals[1]);
        var b = Dot(normals[0], normals[2]);
        var c = Dot(normals[1], normals[2]);
        var determinant3 =
            1m + (2m * a * b * c) - (a * a) - (b * b) - (c * c);
        if (determinant3 <= 0m)
            return null;

        var r0 = right[0];
        var r1 = right[1];
        var r2 = right[2];

        return new[]
        {
            ((1m - (c * c)) * r0 + ((b * c) - a) * r1 + ((a * c) - b) * r2) / determinant3,
            (((b * c) - a) * r0 + (1m - (b * b)) * r1 + ((a * b) - c) * r2) / determinant3,
            (((a * c) - b) * r0 + ((a * b) - c) * r1 + (1m - (a * a)) * r2) / determinant3
        };
    }

    private static bool IsFeasible(
        CombatVector3 displacement,
        IReadOnlyList<CombatVector3> normals) =>
        normals.All(normal => Dot(displacement, normal) >= 0m);

    private static CombatVector3 Normalize(CombatVector3 value)
    {
        var lengthSquared = Dot(value, value);
        if (lengthSquared == 0m)
            throw new ArgumentException("Contact normals must be non-zero.", nameof(value));

        var length = Sqrt(lengthSquared);
        return new CombatVector3(value.X / length, value.Y / length, value.Z / length);
    }

    private static decimal Dot(CombatVector3 first, CombatVector3 second) =>
        (first.X * second.X) + (first.Y * second.Y) + (first.Z * second.Z);

    private static decimal Sqrt(decimal value)
    {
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
