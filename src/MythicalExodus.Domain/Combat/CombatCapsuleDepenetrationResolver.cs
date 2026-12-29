namespace MythicalExodus.Domain.Combat;

/// <summary>Terminal result of a bounded capsule depenetration candidate search.</summary>
public enum CombatCapsuleDepenetrationStatus
{
    AlreadySeparated,
    Resolved,
    NoValidatedCandidate
}

/// <summary>
/// Immutable, non-mutating result. The correction is a translation only; callers
/// must apply it atomically and must not treat an unsuccessful result as movement.
/// </summary>
public sealed record CombatCapsuleDepenetrationResult
{
    public CombatCapsuleDepenetrationResult(
        CombatCapsuleDepenetrationStatus status,
        CombatVector3 correction,
        int candidatesTested)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(candidatesTested);
        Status = status;
        Correction = correction;
        CandidatesTested = candidatesTested;
    }

    public CombatCapsuleDepenetrationStatus Status { get; }
    public CombatVector3 Correction { get; }
    public int CandidatesTested { get; }
}

/// <summary>
/// Conservative, deterministic depenetration candidate resolver for a translating
/// capsule overlapping stationary AABBs. It never mutates the capsule or obstacles.
/// Every returned correction is validated against the complete obstacle snapshot.
/// It searches individual escape directions, pairwise combinations and their total;
/// it does not claim a globally minimal translation for arbitrary obstacle unions.
/// If no candidate is validated, it fails explicitly rather than applying a push.
/// </summary>
public static class CombatCapsuleDepenetrationResolver
{
    private readonly record struct Candidate(CombatVector3 Displacement, decimal LengthSquared);

    /// <summary>
    /// Finds a validated translation that removes positive penetration from every
    /// supplied obstacle. A positive separation margin avoids returning a numerically
    /// marginal tangent. The default margin is one millimetre in world units.
    /// </summary>
    public static CombatCapsuleDepenetrationResult Resolve(
        CombatCapsule capsule,
        IEnumerable<CombatAxisAlignedBox> obstacles,
        decimal separationMargin = 0.001m,
        int maximumCandidates = 256)
    {
        ArgumentNullException.ThrowIfNull(capsule);
        ArgumentNullException.ThrowIfNull(obstacles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(separationMargin);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumCandidates);

        var obstacleArray = obstacles.ToArray();
        if (obstacleArray.Any(obstacle => obstacle is null))
            throw new ArgumentException("Obstacle collections cannot contain null entries.", nameof(obstacles));

        var escapeDirections = new List<CombatVector3>();
        foreach (var obstacle in obstacleArray)
        {
            var hit = CombatCapsuleBoxSweepQuery.Sweep(capsule, CombatVector3.Zero, obstacle);
            if (hit is null || hit.PenetrationDepth <= 0m)
                continue;

            escapeDirections.Add(hit.Normal * (hit.PenetrationDepth + separationMargin));
        }

        if (escapeDirections.Count == 0)
            return new CombatCapsuleDepenetrationResult(
                CombatCapsuleDepenetrationStatus.AlreadySeparated,
                CombatVector3.Zero,
                0);

        // Sort before combination generation so obstacle enumeration order cannot
        // change the candidate set or tie-breaking.
        var ordered = escapeDirections
            .Distinct()
            .OrderBy(value => value.X)
            .ThenBy(value => value.Y)
            .ThenBy(value => value.Z)
            .ToArray();

        var candidates = new List<Candidate>();
        bool AddCandidate(CombatVector3 displacement)
        {
            if (displacement == CombatVector3.Zero ||
                candidates.Any(candidate => candidate.Displacement == displacement))
                return true;
            if (candidates.Count >= maximumCandidates)
                return false;

            candidates.Add(new Candidate(displacement, LengthSquared(displacement)));
            return true;
        }

        var candidateLimitReached = false;
        foreach (var direction in ordered)
        {
            if (!AddCandidate(direction))
            {
                candidateLimitReached = true;
                break;
            }
        }

        if (!candidateLimitReached)
        {
            for (var first = 0; first < ordered.Length && !candidateLimitReached; first++)
            {
                for (var second = first + 1; second < ordered.Length; second++)
                {
                    if (!AddCandidate(ordered[first] + ordered[second]))
                    {
                        candidateLimitReached = true;
                        break;
                    }
                }
            }
        }

        if (!candidateLimitReached)
        {
            var combined = CombatVector3.Zero;
            foreach (var direction in ordered)
                combined += direction;
            AddCandidate(combined);
        }

        candidates.Sort(CompareCandidates);

        var tested = 0;
        foreach (var candidate in candidates)
        {
            tested++;
            var corrected = Translate(capsule, candidate.Displacement);
            if (IsClear(corrected, obstacleArray))
            {
                return new CombatCapsuleDepenetrationResult(
                    CombatCapsuleDepenetrationStatus.Resolved,
                    candidate.Displacement,
                    tested);
            }
        }

        return new CombatCapsuleDepenetrationResult(
            CombatCapsuleDepenetrationStatus.NoValidatedCandidate,
            CombatVector3.Zero,
            tested);
    }

    private static bool IsClear(
        CombatCapsule capsule,
        IReadOnlyList<CombatAxisAlignedBox> obstacles)
    {
        foreach (var obstacle in obstacles)
        {
            var hit = CombatCapsuleBoxSweepQuery.Sweep(capsule, CombatVector3.Zero, obstacle);
            if (hit is not null && hit.PenetrationDepth > 0m)
                return false;
        }

        return true;
    }

    private static CombatCapsule Translate(CombatCapsule capsule, CombatVector3 displacement) =>
        new(capsule.Start + displacement, capsule.End + displacement, capsule.Radius);

    private static decimal LengthSquared(CombatVector3 value) =>
        (value.X * value.X) + (value.Y * value.Y) + (value.Z * value.Z);

    private static int CompareCandidates(Candidate first, Candidate second)
    {
        var length = first.LengthSquared.CompareTo(second.LengthSquared);
        if (length != 0)
            return length;

        var x = first.Displacement.X.CompareTo(second.Displacement.X);
        if (x != 0)
            return x;
        var y = first.Displacement.Y.CompareTo(second.Displacement.Y);
        return y != 0 ? y : first.Displacement.Z.CompareTo(second.Displacement.Z);
    }
}
