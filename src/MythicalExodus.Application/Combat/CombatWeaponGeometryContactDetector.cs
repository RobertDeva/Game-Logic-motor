using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

public sealed record CombatWeaponGeometryContactCandidate(
    EntityId AttackerId, EntityId DefenderId, long ActionInstanceId,
    string WeaponPartId, int DefenderShapeIndex);

/// <summary>
/// Tests an explicit weapon pose against an authored defender profile.
/// The supplied pose must represent the weapon at the action's current logical tick.
/// </summary>
public static class CombatWeaponGeometryContactDetector
{
    public static IReadOnlyList<CombatWeaponGeometryContactCandidate> FindContacts(
        CombatScheduledActionSnapshot action,
        CombatWeaponCollisionProfile weaponProfile,
        CombatWeaponPose weaponPose,
        CombatCollisionProfile defenderProfile,
        CombatantSpatialState defenderState)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(weaponProfile);
        ArgumentNullException.ThrowIfNull(weaponPose);
        ArgumentNullException.ThrowIfNull(defenderProfile);
        ArgumentNullException.ThrowIfNull(defenderState);

        if (action.CombatantId.IsEmpty)
            throw new ArgumentException("The scheduled action must have a valid owner.", nameof(action));
        if (action.CombatantId == defenderState.CombatantId)
            throw new ArgumentException("A weapon cannot generate contact against its owner.", nameof(defenderState));
        if (action.Kind is not (CombatScheduledActionKind.Offensive or CombatScheduledActionKind.CombatArt))
            throw new ArgumentException("Only offensive actions can generate weapon contacts.", nameof(action));
        if (!action.Execution.IsHitboxActive)
            return Array.Empty<CombatWeaponGeometryContactCandidate>();

        var weaponShapes = weaponProfile.ToWorldShapes(weaponPose);
        var targetShapes = defenderProfile.ToWorldShapes(defenderState);
        if (weaponShapes.Count == 0 || targetShapes.Count == 0)
            return Array.Empty<CombatWeaponGeometryContactCandidate>();

        var contacts = new List<CombatWeaponGeometryContactCandidate>();
        for (var partIndex = 0; partIndex < weaponShapes.Count; partIndex++)
        {
            for (var targetIndex = 0; targetIndex < targetShapes.Count; targetIndex++)
            {
                if (!CombatGeometryQuery.Intersects(weaponShapes[partIndex], targetShapes[targetIndex]))
                    continue;

                contacts.Add(new CombatWeaponGeometryContactCandidate(
                    action.CombatantId, defenderState.CombatantId, action.ActionInstanceId,
                    weaponProfile.Parts[partIndex].Id, targetIndex));
            }
        }
        return Array.AsReadOnly(contacts.ToArray());
    }
}
