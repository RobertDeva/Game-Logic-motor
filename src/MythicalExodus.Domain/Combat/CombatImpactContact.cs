namespace MythicalExodus.Domain.Combat;

/// <summary>Actual weapon/body contact geometry produced after spatial simulation.</summary>
public sealed record CombatImpactContact
{
    public CombatImpactContact(
        string weaponPartId,
        string defenderZoneId,
        CombatVector3 point,
        CombatVector3? normal,
        decimal penetrationDepth,
        CombatVector3? relativeVelocity = null,
        decimal? closingSpeedMetersPerSecond = null,
        decimal timeFraction = 1m)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(weaponPartId);
        ArgumentException.ThrowIfNullOrWhiteSpace(defenderZoneId);
        ArgumentOutOfRangeException.ThrowIfNegative(penetrationDepth);
        if (closingSpeedMetersPerSecond is < 0m)
            throw new ArgumentOutOfRangeException(nameof(closingSpeedMetersPerSecond));
        if (timeFraction < 0m || timeFraction > 1m)
            throw new ArgumentOutOfRangeException(nameof(timeFraction));
        WeaponPartId = weaponPartId.Trim();
        DefenderZoneId = defenderZoneId.Trim();
        Point = point;
        Normal = normal;
        PenetrationDepth = penetrationDepth;
        RelativeVelocity = relativeVelocity;
        ClosingSpeedMetersPerSecond = closingSpeedMetersPerSecond;
        TimeFraction = timeFraction;
    }

    public string WeaponPartId { get; }
    public string DefenderZoneId { get; }
    public CombatVector3 Point { get; }
    public CombatVector3? Normal { get; }
    public decimal PenetrationDepth { get; }
    public CombatVector3? RelativeVelocity { get; }
    public decimal? ClosingSpeedMetersPerSecond { get; }
    public decimal TimeFraction { get; }
}
