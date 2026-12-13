namespace MythicalExodus.Domain.Combat;

/// <summary>Actual weapon/body contact geometry produced after spatial simulation.</summary>
public sealed record CombatImpactContact
{
    public CombatImpactContact(
        string weaponPartId,
        string defenderZoneId,
        CombatVector3 point,
        CombatVector3? normal,
        decimal penetrationDepth)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(weaponPartId);
        ArgumentException.ThrowIfNullOrWhiteSpace(defenderZoneId);
        ArgumentOutOfRangeException.ThrowIfNegative(penetrationDepth);
        WeaponPartId = weaponPartId.Trim();
        DefenderZoneId = defenderZoneId.Trim();
        Point = point;
        Normal = normal;
        PenetrationDepth = penetrationDepth;
    }

    public string WeaponPartId { get; }
    public string DefenderZoneId { get; }
    public CombatVector3 Point { get; }
    public CombatVector3? Normal { get; }
    public decimal PenetrationDepth { get; }
}
