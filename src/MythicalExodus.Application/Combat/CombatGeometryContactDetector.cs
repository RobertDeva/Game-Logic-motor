using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// A deterministic geometric contact candidate. It is evidence of shape intersection,
/// not an applied impact; the scheduled-action validator and impact coordinator remain authoritative.
/// </summary>
public sealed record CombatGeometryContactCandidate(
    EntityId AttackerId,
    EntityId DefenderId,
    long ActionInstanceId,
    int AttackerShapeIndex,
    int DefenderShapeIndex);

/// <summary>
/// Builds contact candidates from explicitly authored local profiles and the current
/// authoritative spatial snapshots. Call only for the simulation tick being resolved.
/// </summary>
public static class CombatGeometryContactDetector
{
    public static IReadOnlyList<CombatGeometryContactCandidate> FindContacts(
        CombatScheduledActionSnapshot offensiveAction,
        CombatCollisionProfile attackerProfile,
        CombatantSpatialState attackerState,
        CombatCollisionProfile defenderProfile,
        CombatantSpatialState defenderState)
    {
        ArgumentNullException.ThrowIfNull(offensiveAction);
        ArgumentNullException.ThrowIfNull(attackerProfile);
        ArgumentNullException.ThrowIfNull(attackerState);
        ArgumentNullException.ThrowIfNull(defenderProfile);
        ArgumentNullException.ThrowIfNull(defenderState);

        if (offensiveAction.CombatantId != attackerState.CombatantId)
            throw new ArgumentException("The action owner and attacker spatial state must match.", nameof(attackerState));
        if (attackerState.CombatantId == defenderState.CombatantId)
            throw new ArgumentException("An attacker cannot generate a contact candidate against itself.", nameof(defenderState));
        if (offensiveAction.Kind is not (CombatScheduledActionKind.Offensive or CombatScheduledActionKind.CombatArt))
            throw new ArgumentException("Only offensive actions can generate attack contact candidates.", nameof(offensiveAction));
        if (!offensiveAction.Execution.IsHitboxActive)
            return Array.Empty<CombatGeometryContactCandidate>();

        var attackShapes = attackerProfile.ToWorldShapes(attackerState);
        var bodyShapes = defenderProfile.ToWorldShapes(defenderState);
        if (attackShapes.Count == 0 || bodyShapes.Count == 0)
            return Array.Empty<CombatGeometryContactCandidate>();

        var contacts = new List<CombatGeometryContactCandidate>();
        for (var attackIndex = 0; attackIndex < attackShapes.Count; attackIndex++)
        {
            for (var bodyIndex = 0; bodyIndex < bodyShapes.Count; bodyIndex++)
            {
                if (!CombatSpatialMap.MayOverlap(attackShapes[attackIndex], bodyShapes[bodyIndex]) ||
                    !CombatGeometryQuery.Intersects(attackShapes[attackIndex], bodyShapes[bodyIndex]))
                    continue;

                contacts.Add(new CombatGeometryContactCandidate(
                    attackerState.CombatantId,
                    defenderState.CombatantId,
                    offensiveAction.ActionInstanceId,
                    attackIndex,
                    bodyIndex));
            }
        }

        return Array.AsReadOnly(contacts.ToArray());
    }
}
