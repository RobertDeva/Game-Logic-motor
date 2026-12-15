namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Immutable weapon-local pose value.
/// Axes form a right-handed orthonormal basis; no animation is inferred.
/// </summary>
public sealed record CombatWeaponPose
{
    private const decimal Tolerance = 0.0001m;

    public CombatWeaponPose(CombatVector3 origin, CombatVector3 right, CombatVector3 up, CombatVector3 forward)
    {
        if (!IsUnit(right) || !IsUnit(up) || !IsUnit(forward) ||
            Math.Abs(Dot(right, up)) > Tolerance ||
            Math.Abs(Dot(right, forward)) > Tolerance ||
            Math.Abs(Dot(up, forward)) > Tolerance ||
            Math.Abs(Dot(Cross(right, up), forward) - 1m) > Tolerance)
            throw new ArgumentException("Weapon pose axes must form a right-handed orthonormal basis.");

        Origin = origin;
        Right = right;
        Up = up;
        Forward = forward;
    }

    public CombatVector3 Origin { get; }
    public CombatVector3 Right { get; }
    public CombatVector3 Up { get; }
    public CombatVector3 Forward { get; }

    public CombatVector3 TransformPoint(CombatVector3 localPoint) =>
        Origin + (Right * localPoint.X) + (Up * localPoint.Y) + (Forward * localPoint.Z);

}

