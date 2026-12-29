namespace MythicalExodus.Domain.Combat;

/// <summary>Terminal condition for a bounded capsule movement solve.</summary>
public enum CombatCapsuleMovementSolveStatus
{
    Completed,
    InitialPenetrationRequiresDepenetration,
    ContactIterationLimitReached,
    NoProgress
}

/// <summary>
/// Immutable result of resolving one requested capsule displacement against a set
/// of stationary axis-aligned obstacles.
/// </summary>
public sealed record CombatCapsuleMovementSolveResult
{
    public CombatCapsuleMovementSolveResult(
        CombatVector3 appliedDisplacement,
        CombatVector3 remainingDisplacement,
        int contactIterations,
        CombatCapsuleMovementSolveStatus status,
        IEnumerable<CombatVector3> encounteredNormals)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(contactIterations);
        ArgumentNullException.ThrowIfNull(encounteredNormals);

        AppliedDisplacement = appliedDisplacement;
        RemainingDisplacement = remainingDisplacement;
        ContactIterations = contactIterations;
        Status = status;
        EncounteredNormals = Array.AsReadOnly(encounteredNormals.ToArray());
    }

    /// <summary>Displacement that the caller may safely apply to the capsule position.</summary>
    public CombatVector3 AppliedDisplacement { get; }

    /// <summary>Unresolved displacement; it has not been included in AppliedDisplacement.</summary>
    public CombatVector3 RemainingDisplacement { get; }

    public int ContactIterations { get; }
    public CombatCapsuleMovementSolveStatus Status { get; }
    public IReadOnlyList<CombatVector3> EncounteredNormals { get; }
}

/// <summary>
/// Bounded, deterministic movement solve for a translating capsule and stationary
/// axis-aligned boxes. It repeatedly advances to the earliest blocking contact and
/// projects the remaining displacement against all contacts at that time.
/// This is a pure query/response utility; it does not mutate entity state.
/// </summary>
public static class CombatCapsuleMovementSolver
{
    private const int DefaultMaximumContactIterations = 8;
    private const decimal SimultaneousContactTimeTolerance = 0.000000000000000001m;

    private sealed record CandidateHit(CombatCapsuleBoxSweepHit Hit);

    /// <summary>
    /// Resolves a capsule displacement against the supplied obstacles.
    /// Initial positive penetration is reported without moving; depenetration is a
    /// separate policy and is deliberately not guessed by this solver.
    /// Contacts within the fixed time tolerance of the earliest hit form one manifold.
    /// </summary>
    public static CombatCapsuleMovementSolveResult Solve(
        CombatCapsule capsule,
        CombatVector3 requestedDisplacement,
        IEnumerable<CombatAxisAlignedBox> obstacles,
        int maximumContactIterations = DefaultMaximumContactIterations)
    {
        ArgumentNullException.ThrowIfNull(capsule);
        ArgumentNullException.ThrowIfNull(obstacles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumContactIterations);

        var obstacleArray = obstacles.ToArray();
        if (obstacleArray.Any(obstacle => obstacle is null))
            throw new ArgumentException("Obstacle collections cannot contain null entries.", nameof(obstacles));

        var currentCapsule = capsule;
        var remaining = requestedDisplacement;
        var applied = CombatVector3.Zero;
        var encounteredNormals = new List<CombatVector3>();
        var iterations = 0;

        while (remaining != CombatVector3.Zero && iterations < maximumContactIterations)
        {
            var blockingHits = new List<CandidateHit>();
            foreach (var obstacle in obstacleArray)
            {
                var hit = CombatCapsuleBoxSweepQuery.Sweep(currentCapsule, remaining, obstacle);
                if (hit is null)
                    continue;

                if (hit.StartedOverlapping && hit.PenetrationDepth > 0m)
                {
                    return CreateResult(
                        applied,
                        remaining,
                        iterations,
                        CombatCapsuleMovementSolveStatus.InitialPenetrationRequiresDepenetration,
                        encounteredNormals);
                }

                // A tangent or separating contact must not trap the solver at t=0.
                if (Dot(remaining, hit.Normal) < 0m)
                    blockingHits.Add(new CandidateHit(hit));
            }

            if (blockingHits.Count == 0)
            {
                applied += remaining;
                remaining = CombatVector3.Zero;
                return CreateResult(
                    applied,
                    remaining,
                    iterations,
                    CombatCapsuleMovementSolveStatus.Completed,
                    encounteredNormals);
            }

            var earliestTime = blockingHits.Min(candidate => candidate.Hit.TimeFraction);
            var simultaneousNormals = blockingHits
                .Where(candidate =>
                    candidate.Hit.TimeFraction - earliestTime <= SimultaneousContactTimeTolerance)
                .Select(candidate => candidate.Hit.Normal)
                .ToArray();

            var travelled = remaining * earliestTime;
            applied += travelled;
            currentCapsule = Translate(currentCapsule, travelled);
            var unconsumed = remaining - travelled;
            var projected = CombatCapsuleMovementContactManifoldResolver.ProjectOntoFeasibleContactCone(
                unconsumed,
                simultaneousNormals);

            encounteredNormals.AddRange(simultaneousNormals);
            iterations++;

            if (unconsumed == CombatVector3.Zero)
            {
                remaining = CombatVector3.Zero;
                return CreateResult(
                    applied,
                    remaining,
                    iterations,
                    CombatCapsuleMovementSolveStatus.Completed,
                    encounteredNormals);
            }

            if (projected == unconsumed)
            {
                return CreateResult(
                    applied,
                    unconsumed,
                    iterations,
                    CombatCapsuleMovementSolveStatus.NoProgress,
                    encounteredNormals);
            }

            remaining = projected;
        }

        var status = remaining == CombatVector3.Zero
            ? CombatCapsuleMovementSolveStatus.Completed
            : CombatCapsuleMovementSolveStatus.ContactIterationLimitReached;

        return CreateResult(applied, remaining, iterations, status, encounteredNormals);
    }

    private static CombatCapsule Translate(CombatCapsule capsule, CombatVector3 displacement) =>
        new(capsule.Start + displacement, capsule.End + displacement, capsule.Radius);

    private static CombatCapsuleMovementSolveResult CreateResult(
        CombatVector3 applied,
        CombatVector3 remaining,
        int iterations,
        CombatCapsuleMovementSolveStatus status,
        IEnumerable<CombatVector3> normals) =>
        new(applied, remaining, iterations, status, normals);

    private static decimal Dot(CombatVector3 first, CombatVector3 second) =>
        (first.X * second.X) + (first.Y * second.Y) + (first.Z * second.Z);
}
