namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Result of resolving one capsule movement against one already-detected contact.
/// This is a single-plane response; callers remain responsible for querying other
/// obstacles and repeating the sweep/response cycle.
/// </summary>
public sealed record CombatCapsuleMovementResponse
{
    public CombatCapsuleMovementResponse(
        CombatVector3 appliedDisplacement,
        CombatVector3 remainingDisplacement,
        CombatVector3 blockingNormal,
        decimal contactTimeFraction,
        bool startedOverlapping)
    {
        if (contactTimeFraction < 0m || contactTimeFraction > 1m)
            throw new ArgumentOutOfRangeException(nameof(contactTimeFraction));

        AppliedDisplacement = appliedDisplacement;
        RemainingDisplacement = remainingDisplacement;
        BlockingNormal = blockingNormal;
        ContactTimeFraction = contactTimeFraction;
        StartedOverlapping = startedOverlapping;
    }

    /// <summary>Movement accepted before and after contact, expressed as one displacement.</summary>
    public CombatVector3 AppliedDisplacement { get; }

    /// <summary>Unconsumed movement after removing only the component directed into the surface.</summary>
    public CombatVector3 RemainingDisplacement { get; }

    /// <summary>Outward obstacle normal supplied by the collision query.</summary>
    public CombatVector3 BlockingNormal { get; }

    public decimal ContactTimeFraction { get; }
    public bool StartedOverlapping { get; }
}

/// <summary>
/// Converts one sweep hit into a non-penetrating single-plane movement response.
/// It does not perform depenetration, friction, bounce, or multi-obstacle iteration.
/// </summary>
public static class CombatCapsuleMovementResponseResolver
{
    public static CombatCapsuleMovementResponse Resolve(
        CombatVector3 requestedDisplacement,
        CombatCapsuleBoxSweepHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);

        var travelledToContact = requestedDisplacement * hit.TimeFraction;
        var remaining = requestedDisplacement - travelledToContact;
        var inwardAmount = Dot(remaining, hit.Normal);

        // Preserve tangential movement and movement away from the surface.
        // Remove only the component that would continue into the obstacle.
        var acceptedRemainder = inwardAmount < 0m
            ? remaining - (hit.Normal * inwardAmount)
            : remaining;

        return new CombatCapsuleMovementResponse(
            travelledToContact + acceptedRemainder,
            acceptedRemainder,
            hit.Normal,
            hit.TimeFraction,
            hit.StartedOverlapping);
    }

    private static decimal Dot(CombatVector3 first, CombatVector3 second) =>
        (first.X * second.X) + (first.Y * second.Y) + (first.Z * second.Z);
}