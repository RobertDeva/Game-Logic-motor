using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Combat;

public enum CombatWeaponExecutionKind
{
    Cut = 0,
    Thrust = 1
}

public sealed record CombatWeaponExecutionQualityResult(
    CombatWeaponExecutionKind Kind,
    bool IsValid,
    decimal DamageMultiplier,
    string? FailureCode);

/// <summary>
/// Validates measured weapon execution independently of collision detection.
/// Vectors are supplied by authored movement/pose data; this validator never
/// guesses a blade edge, cut plane, thrust axis, or trajectory.
/// </summary>
public static class CombatWeaponExecutionQualityValidator
{
    private const decimal CutCosine = 0.4226182617406994361869784896m; // cos(65 degrees)
    private const decimal ThrustCosine = 0.9510565162951535721164393334m; // cos(18 degrees)

    public static CombatWeaponExecutionQualityResult ValidateCut(
        CombatVector3 activeEdgeOrientation,
        CombatVector3 expectedCutPlaneOrientation,
        decimal relativeBladeSpeedMetersPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(relativeBladeSpeedMetersPerSecond);
        if (!IsWithinAngularTolerance(activeEdgeOrientation, expectedCutPlaneOrientation, CutCosine))
            return Invalid(CombatWeaponExecutionKind.Cut, "combat.weapon.cut_orientation_out_of_tolerance");
        if (relativeBladeSpeedMetersPerSecond < 2m)
            return Invalid(CombatWeaponExecutionKind.Cut, "combat.weapon.cut_speed_below_minimum");

        return new CombatWeaponExecutionQualityResult(
            CombatWeaponExecutionKind.Cut,
            true,
            relativeBladeSpeedMetersPerSecond < 3m ? 0.65m : 1m,
            null);
    }

    public static CombatWeaponExecutionQualityResult ValidateThrust(
        CombatVector3 thrustAxis,
        CombatVector3 intendedThrustAxis,
        decimal relativeTipSpeedMetersPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(relativeTipSpeedMetersPerSecond);
        if (!IsWithinAngularTolerance(thrustAxis, intendedThrustAxis, ThrustCosine))
            return Invalid(CombatWeaponExecutionKind.Thrust, "combat.weapon.thrust_alignment_out_of_tolerance");
        if (relativeTipSpeedMetersPerSecond < 1.5m)
            return Invalid(CombatWeaponExecutionKind.Thrust, "combat.weapon.thrust_speed_below_minimum");
        return new CombatWeaponExecutionQualityResult(CombatWeaponExecutionKind.Thrust, true, 1m, null);
    }


    public static CombatWeaponExecutionQualityResult ValidateCutFromContact(
        CombatContactKinematics contactKinematics,
        CombatVector3 activeEdgeOrientation,
        CombatVector3 expectedCutPlaneOrientation)
    {
        ArgumentNullException.ThrowIfNull(contactKinematics);
        return ValidateCut(
            activeEdgeOrientation,
            expectedCutPlaneOrientation,
            Magnitude(contactKinematics.RelativeVelocity));
    }

    public static CombatWeaponExecutionQualityResult ValidateThrustFromContact(
        CombatContactKinematics contactKinematics,
        CombatVector3 thrustAxis,
        CombatVector3 intendedThrustAxis)
    {
        ArgumentNullException.ThrowIfNull(contactKinematics);
        return ValidateThrust(
            thrustAxis,
            intendedThrustAxis,
            Magnitude(contactKinematics.RelativeVelocity));
    }

    private static bool IsWithinAngularTolerance(
        CombatVector3 actual,
        CombatVector3 expected,
        decimal minimumCosine)
    {
        var actualLengthSquared = Dot(actual, actual);
        var expectedLengthSquared = Dot(expected, expected);
        if (actualLengthSquared == 0m || expectedLengthSquared == 0m)
            return false;
        var dot = Dot(actual, expected);
        if (dot <= 0m)
            return false;
        return (dot * dot) >=
               (minimumCosine * minimumCosine * actualLengthSquared * expectedLengthSquared);
    }


    private static decimal Magnitude(CombatVector3 vector)
    {
        var squared = Dot(vector, vector);
        if (squared == 0m)
            return 0m;
        var estimate = squared >= 1m ? squared : 1m;
        for (var iteration = 0; iteration < 64; iteration++)
        {
            var next = (estimate + (squared / estimate)) / 2m;
            if (next == estimate)
                return estimate;
            estimate = next;
        }
        return estimate;
    }

    private static decimal Dot(CombatVector3 first, CombatVector3 second) =>
        (first.X * second.X) + (first.Y * second.Y) + (first.Z * second.Z);

    private static CombatWeaponExecutionQualityResult Invalid(CombatWeaponExecutionKind kind, string code) =>
        new(kind, false, 0m, code);
}
