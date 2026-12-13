using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

public sealed record CombatWeaponGeometryContactCandidate(
    EntityId AttackerId, EntityId DefenderId, long ActionInstanceId,
    string WeaponPartId, int DefenderShapeIndex);

/// <summary>Detects weapon-to-body contact from the authoritative wielder state and an explicit local weapon pose.</summary>
public static class CombatWeaponGeometryContactDetector
{
    public static IReadOnlyList<CombatWeaponGeometryContactCandidate> FindContacts(
        CombatScheduledActionSnapshot action,
        CombatWeaponCollisionProfile weaponProfile,
        CombatWeaponPose weaponPose,
        CombatantSpatialState attackerState,
        CombatCollisionProfile defenderProfile,
        CombatantSpatialState defenderState)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(weaponProfile);
        ArgumentNullException.ThrowIfNull(weaponPose);
        ArgumentNullException.ThrowIfNull(attackerState);
        ArgumentNullException.ThrowIfNull(defenderProfile);
        ArgumentNullException.ThrowIfNull(defenderState);

        if (action.CombatantId != attackerState.CombatantId)
            throw new ArgumentException("The action owner and weapon wielder state must match.", nameof(attackerState));
        if (action.CombatantId == defenderState.CombatantId)
            throw new ArgumentException("A weapon cannot generate contact against its owner.", nameof(defenderState));
        if (action.Kind is not (CombatScheduledActionKind.Offensive or CombatScheduledActionKind.CombatArt))
            throw new ArgumentException("Only offensive actions can generate weapon contacts.", nameof(action));
        if (!action.Execution.IsHitboxActive)
            return Array.Empty<CombatWeaponGeometryContactCandidate>();

        var weaponShapes = weaponProfile.ToWorldShapes(weaponPose, attackerState);
        var targetShapes = defenderProfile.ToWorldShapes(defenderState);
        if (weaponShapes.Count == 0 || targetShapes.Count == 0)
            return Array.Empty<CombatWeaponGeometryContactCandidate>();

        var contacts = new List<CombatWeaponGeometryContactCandidate>();
        for (var partIndex = 0; partIndex < weaponShapes.Count; partIndex++)
        {
            for (var targetIndex = 0; targetIndex < targetShapes.Count; targetIndex++)
            {
                if (!CombatSpatialMap.MayOverlap(weaponShapes[partIndex], targetShapes[targetIndex]) ||
                    !CombatGeometryQuery.Intersects(weaponShapes[partIndex], targetShapes[targetIndex]))
                    continue;
                contacts.Add(new CombatWeaponGeometryContactCandidate(
                    action.CombatantId, defenderState.CombatantId, action.ActionInstanceId,
                    weaponProfile.Parts[partIndex].Id, targetIndex));
            }
        }
        return Array.AsReadOnly(contacts.ToArray());
    }
    /// <summary>
    /// Tests the weapon and target volumes across the preceding logical tick.
    /// The interval is sampled at the weapon profile's authored substep count
    /// when any weapon point moves beyond its authored threshold.
    /// </summary>
    public static IReadOnlyList<CombatWeaponGeometryContactCandidate> FindSweptContacts(
        CombatScheduledActionSnapshot action,
        CombatWeaponCollisionProfile weaponProfile,
        CombatWeaponPose previousWeaponPose,
        CombatWeaponPose currentWeaponPose,
        CombatantSpatialState previousAttackerState,
        CombatantSpatialState currentAttackerState,
        CombatCollisionProfile defenderProfile,
        CombatantSpatialState previousDefenderState,
        CombatantSpatialState currentDefenderState)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(weaponProfile);
        ArgumentNullException.ThrowIfNull(previousWeaponPose);
        ArgumentNullException.ThrowIfNull(currentWeaponPose);
        ArgumentNullException.ThrowIfNull(previousAttackerState);
        ArgumentNullException.ThrowIfNull(currentAttackerState);
        ArgumentNullException.ThrowIfNull(defenderProfile);
        ArgumentNullException.ThrowIfNull(previousDefenderState);
        ArgumentNullException.ThrowIfNull(currentDefenderState);

        if (action.CombatantId != previousAttackerState.CombatantId ||
            action.CombatantId != currentAttackerState.CombatantId)
            throw new ArgumentException("The action owner and both weapon wielder snapshots must match.", nameof(currentAttackerState));
        if (action.CombatantId == currentDefenderState.CombatantId ||
            currentDefenderState.CombatantId != previousDefenderState.CombatantId)
            throw new ArgumentException("Previous/current defender snapshots must identify one opponent.", nameof(currentDefenderState));
        if (action.Kind is not (CombatScheduledActionKind.Offensive or CombatScheduledActionKind.CombatArt))
            throw new ArgumentException("Only offensive actions can generate weapon contacts.", nameof(action));
        if (!action.Execution.IsHitboxActive)
            return Array.Empty<CombatWeaponGeometryContactCandidate>();

        var previousWeaponShapes = weaponProfile.ToWorldShapes(previousWeaponPose, previousAttackerState);
        var currentWeaponShapes = weaponProfile.ToWorldShapes(currentWeaponPose, currentAttackerState);
        var previousTargetShapes = defenderProfile.ToWorldShapes(previousDefenderState);
        var currentTargetShapes = defenderProfile.ToWorldShapes(currentDefenderState);
        if (previousWeaponShapes.Count == 0 || previousTargetShapes.Count == 0)
            return Array.Empty<CombatWeaponGeometryContactCandidate>();
        if (previousWeaponShapes.Count != currentWeaponShapes.Count ||
            previousTargetShapes.Count != currentTargetShapes.Count)
            throw new InvalidOperationException("Collision profile shape counts cannot change during one tick.");

        var maximumPointDisplacementSquared = 0m;
        for (var index = 0; index < previousWeaponShapes.Count; index++)
            maximumPointDisplacementSquared = Math.Max(
                maximumPointDisplacementSquared,
                MaximumEndpointDisplacementSquared(previousWeaponShapes[index], currentWeaponShapes[index]));

        // A moving defender can cross a stationary weapon between endpoint samples.
        // Bound relative motion by considering both sides of every candidate pair.
        for (var index = 0; index < previousTargetShapes.Count; index++)
            maximumPointDisplacementSquared = Math.Max(
                maximumPointDisplacementSquared,
                MaximumEndpointDisplacementSquared(previousTargetShapes[index], currentTargetShapes[index]));

        var substeps = CalculateSubsteps(
            maximumPointDisplacementSquared,
            weaponProfile.SubstepThresholdMeters,
            weaponProfile.SubstepsPerTick);

        var contacts = new List<CombatWeaponGeometryContactCandidate>();
        for (var weaponIndex = 0; weaponIndex < previousWeaponShapes.Count; weaponIndex++)
        {
            for (var targetIndex = 0; targetIndex < previousTargetShapes.Count; targetIndex++)
            {
                var intersects = false;
                for (var step = 0; step <= substeps; step++)
                {
                    var amount = (decimal)step / substeps;
                    var weaponAtStep = Interpolate(
                        previousWeaponShapes[weaponIndex], currentWeaponShapes[weaponIndex], amount);
                    var targetAtStep = Interpolate(
                        previousTargetShapes[targetIndex], currentTargetShapes[targetIndex], amount);
                    if (!CombatSpatialMap.MayOverlap(weaponAtStep, targetAtStep) ||
                        !CombatGeometryQuery.Intersects(weaponAtStep, targetAtStep))
                        continue;
                    intersects = true;
                    break;
                }

                if (intersects)
                {
                    contacts.Add(new CombatWeaponGeometryContactCandidate(
                        action.CombatantId,
                        currentDefenderState.CombatantId,
                        action.ActionInstanceId,
                        weaponProfile.Parts[weaponIndex].Id,
                        targetIndex));
                }
            }
        }

        return Array.AsReadOnly(contacts.ToArray());
    }

    // The profile's authored count is a minimum; faster motion receives more
    // samples so no endpoint advances farther than the configured threshold.
    private static int CalculateSubsteps(decimal maximumDisplacementSquared, decimal threshold, int minimumSubsteps)
    {
        var thresholdSquared = threshold * threshold;
        if (maximumDisplacementSquared <= thresholdSquared)
            return 1;

        var substeps = minimumSubsteps;
        while (maximumDisplacementSquared > thresholdSquared * substeps * substeps)
        {
            if (substeps == 256)
                throw new InvalidOperationException("Weapon sweep exceeds the supported per-tick subdivision limit.");
            substeps++;
        }

        return substeps;
    }

    private static decimal MaximumEndpointDisplacementSquared(
        ICombatCollisionShape previous,
        ICombatCollisionShape current)
    {
        return (previous, current) switch
        {
            (CombatSphere a, CombatSphere b) => DistanceSquared(a.Center, b.Center),
            (CombatCapsule a, CombatCapsule b) => Math.Max(
                DistanceSquared(a.Start, b.Start),
                DistanceSquared(a.End, b.End)),
            _ => throw new InvalidOperationException("Collision shape type cannot change during a tick.")
        };
    }

    private static ICombatCollisionShape Interpolate(
        ICombatCollisionShape previous,
        ICombatCollisionShape current,
        decimal amount)
    {
        return (previous, current) switch
        {
            (CombatSphere a, CombatSphere b) =>
                new CombatSphere(Lerp(a.Center, b.Center, amount), a.Radius),
            (CombatCapsule a, CombatCapsule b) =>
                new CombatCapsule(
                    Lerp(a.Start, b.Start, amount),
                    Lerp(a.End, b.End, amount),
                    a.Radius),
            _ => throw new InvalidOperationException("Collision shape type cannot change during a tick.")
        };
    }

    private static CombatVector3 Lerp(CombatVector3 from, CombatVector3 to, decimal amount) =>
        from + ((to - from) * amount);

    private static decimal DistanceSquared(CombatVector3 first, CombatVector3 second)
    {
        var delta = first - second;
        return (delta.X * delta.X) + (delta.Y * delta.Y) + (delta.Z * delta.Z);
    }

}
