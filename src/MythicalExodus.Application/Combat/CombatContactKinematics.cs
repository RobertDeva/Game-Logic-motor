using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Combat;

/// <summary>Relative motion measured at one geometric contact point.</summary>
public sealed record CombatContactKinematics(
    CombatVector3 RelativeVelocity,
    decimal ClosingSpeedMetersPerSecond);

/// <summary>
/// Resolves contact-point relative velocity after geometric contact is known.
/// Velocities must already include each body's translational and rotational
/// contribution at the same world-space point and use metres per second.
/// </summary>
public static class CombatContactKinematicsCalculator
{
    public static CombatContactKinematics Calculate(
        CombatContactManifold manifold,
        CombatVector3 firstBodyPointVelocity,
        CombatVector3 secondBodyPointVelocity)
    {
        ArgumentNullException.ThrowIfNull(manifold);
        var relative = secondBodyPointVelocity - firstBodyPointVelocity;
        if (!manifold.Normal.HasValue)
            return new CombatContactKinematics(relative, 0m);

        var normal = manifold.Normal.Value;
        var normalVelocity =
            (relative.X * normal.X) + (relative.Y * normal.Y) + (relative.Z * normal.Z);
        return new CombatContactKinematics(relative, Math.Max(0m, -normalVelocity));
    }
}
