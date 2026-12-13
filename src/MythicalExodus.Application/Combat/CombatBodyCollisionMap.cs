using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>A stable, content-authored anatomical or structural collision zone.</summary>
public sealed record CombatBodyCollisionZone
{
    public CombatBodyCollisionZone(string id, ICombatLocalCollisionShape shape)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(shape);
        if (shape is not CombatLocalSphere and not CombatLocalCapsule)
            throw new ArgumentException("Unsupported body-zone collision shape.", nameof(shape));
        Id = id.Trim();
        Shape = shape;
    }

    public string Id { get; }
    public ICombatLocalCollisionShape Shape { get; }
}

/// <summary>A named body zone transformed into authoritative world space.</summary>
public sealed record CombatWorldBodyCollisionZone(string Id, ICombatCollisionShape Shape);

/// <summary>
/// Immutable, explicitly-authored collision map for one combatant. Zone identifiers
/// remain stable while world geometry follows the supplied spatial snapshot.
/// No anatomical dimensions or default zones are inferred.
/// </summary>
public sealed class CombatBodyCollisionMap
{
    private readonly CombatBodyCollisionZone[] _zones;

    public CombatBodyCollisionMap(IEnumerable<CombatBodyCollisionZone> zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        _zones = zones.ToArray();
        if (_zones.Any(zone => zone is null))
            throw new ArgumentException("Body collision maps cannot contain null zones.", nameof(zones));
        if (_zones.Select(zone => zone.Id).Distinct(StringComparer.Ordinal).Count() != _zones.Length)
            throw new ArgumentException("Body-zone identifiers must be unique.", nameof(zones));
        Zones = Array.AsReadOnly(_zones);
    }

    public IReadOnlyList<CombatBodyCollisionZone> Zones { get; }

    public IReadOnlyList<CombatWorldBodyCollisionZone> ToWorldZones(CombatantSpatialState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Array.AsReadOnly(_zones.Select(zone =>
            new CombatWorldBodyCollisionZone(zone.Id, Transform(zone.Shape, state))).ToArray());
    }

    private static ICombatCollisionShape Transform(ICombatLocalCollisionShape shape, CombatantSpatialState state) =>
        shape switch
        {
            CombatLocalSphere sphere => new CombatSphere(TransformLocalPoint(sphere.Center, state), sphere.Radius),
            CombatLocalCapsule capsule => new CombatCapsule(
                TransformLocalPoint(capsule.Start, state), TransformLocalPoint(capsule.End, state), capsule.Radius),
            _ => throw new ArgumentException("Unsupported body-zone shape.", nameof(shape))
        };

    public static CombatVector3 TransformLocalPoint(CombatVector3 local, CombatantSpatialState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return
        new(
            state.Position.X + (state.Facing.RightX * local.X) + (state.Facing.ForwardX * local.Z),
            state.Position.Y + local.Y,
            state.Position.Z + (state.Facing.RightZ * local.X) + (state.Facing.ForwardZ * local.Z));
    }
}

/// <summary>One conservative broad-phase pair; it never asserts physical contact.</summary>
public sealed record CombatSpatialCandidate(EntityId First, EntityId Second);

/// <summary>
/// Deterministic broad-phase map over authored body zones. Bounding spheres are
/// conservative: a returned pair must still pass narrow-phase geometry tests.
/// </summary>
public sealed class CombatSpatialMap
{
    private readonly Dictionary<EntityId, IReadOnlyList<CombatWorldBodyCollisionZone>> _entries = [];

    public int Count => _entries.Count;

    public void Register(EntityId entityId, CombatBodyCollisionMap map, CombatantSpatialState state)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A valid entity identifier is required.", nameof(entityId));
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        if (entityId != state.CombatantId)
            throw new ArgumentException("Map owner and spatial state must match.", nameof(state));
        if (!_entries.TryAdd(entityId, map.ToWorldZones(state)))
            throw new InvalidOperationException($"Spatial map entry '{entityId}' already exists.");
    }

    public void Update(EntityId entityId, CombatBodyCollisionMap map, CombatantSpatialState state)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        if (entityId != state.CombatantId)
            throw new ArgumentException("Map owner and spatial state must match.", nameof(state));
        if (!_entries.ContainsKey(entityId))
            throw new KeyNotFoundException($"Spatial map entry '{entityId}' is not registered.");
        _entries[entityId] = map.ToWorldZones(state);
    }

    public bool Remove(EntityId entityId) => _entries.Remove(entityId);

    /// <summary>
    /// Conservative shape-level broad phase. False positives are permitted;
    /// a false result guarantees the supplied sphere/capsule bounds cannot overlap.
    /// </summary>
    public static bool MayOverlap(
        ICombatCollisionShape first,
        ICombatCollisionShape second,
        decimal maximumSeparationMeters = 0m)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumSeparationMeters);
        var (centerA, radiusA) = BoundingSphere(first);
        var (centerB, radiusB) = BoundingSphere(second);
        var delta = centerA - centerB;
        var reach = radiusA + radiusB + maximumSeparationMeters;
        return (delta.X * delta.X) + (delta.Y * delta.Y) + (delta.Z * delta.Z) <= reach * reach;
    }



    public IReadOnlyList<CombatSpatialCandidate> FindPotentialContacts(decimal maximumSeparationMeters = 0m)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumSeparationMeters);
        var bounds = _entries
            .Where(entry => entry.Value.Count > 0)
            .Select(entry => Bounds(entry.Key, entry.Value, maximumSeparationMeters))
            .OrderBy(item => item.MinX)
            .ThenBy(item => item.EntityId.ToString(), StringComparer.Ordinal)
            .ToArray();
        var candidates = new List<CombatSpatialCandidate>();
        for (var first = 0; first < bounds.Length; first++)
        {
            for (var second = first + 1; second < bounds.Length; second++)
            {
                if (bounds[second].MinX > bounds[first].MaxX)
                    break;
                if (bounds[first].MaxY < bounds[second].MinY ||
                    bounds[second].MaxY < bounds[first].MinY ||
                    bounds[first].MaxZ < bounds[second].MinZ ||
                    bounds[second].MaxZ < bounds[first].MinZ)
                    continue;
                if (MayOverlap(
                    _entries[bounds[first].EntityId],
                    _entries[bounds[second].EntityId],
                    maximumSeparationMeters))
                    candidates.Add(new CombatSpatialCandidate(bounds[first].EntityId, bounds[second].EntityId));
            }
        }
        return Array.AsReadOnly(candidates
            .OrderBy(pair => pair.First.ToString(), StringComparer.Ordinal)
            .ThenBy(pair => pair.Second.ToString(), StringComparer.Ordinal)
            .ToArray());
    }

    private readonly record struct EntityBounds(
        EntityId EntityId,
        decimal MinX, decimal MaxX,
        decimal MinY, decimal MaxY,
        decimal MinZ, decimal MaxZ);

    private static EntityBounds Bounds(
        EntityId entityId,
        IReadOnlyList<CombatWorldBodyCollisionZone> zones,
        decimal margin)
    {
        if (zones.Count == 0)
            return new EntityBounds(entityId, 0m, 0m, 0m, 0m, 0m, 0m);
        var minX = decimal.MaxValue;
        var maxX = decimal.MinValue;
        var minY = decimal.MaxValue;
        var maxY = decimal.MinValue;
        var minZ = decimal.MaxValue;
        var maxZ = decimal.MinValue;
        foreach (var zone in zones)
        {
            var (center, radius) = BoundingSphere(zone.Shape);
            minX = Math.Min(minX, center.X - radius - margin);
            maxX = Math.Max(maxX, center.X + radius + margin);
            minY = Math.Min(minY, center.Y - radius - margin);
            maxY = Math.Max(maxY, center.Y + radius + margin);
            minZ = Math.Min(minZ, center.Z - radius - margin);
            maxZ = Math.Max(maxZ, center.Z + radius + margin);
        }
        return new EntityBounds(entityId, minX, maxX, minY, maxY, minZ, maxZ);
    }

    private static bool MayOverlap(
        IReadOnlyList<CombatWorldBodyCollisionZone> first,
        IReadOnlyList<CombatWorldBodyCollisionZone> second,
        decimal margin)
    {
        foreach (var a in first)
        foreach (var b in second)
        {
            if (!MayOverlap(a.Shape, b.Shape, margin))
                continue;
            return true;
        }
        return false;
    }

    private static (CombatVector3 Center, decimal Radius) BoundingSphere(ICombatCollisionShape shape) =>
        shape switch
        {
            CombatSphere sphere => (sphere.Center, sphere.Radius),
            CombatCapsule capsule =>
                ((capsule.Start + capsule.End) * 0.5m,
                 ConservativeHalfLength(capsule.Start, capsule.End) + capsule.Radius),
            _ => throw new ArgumentException("Unsupported world collision shape.", nameof(shape))
        };

    private static decimal ConservativeHalfLength(CombatVector3 a, CombatVector3 b)
    {
        var d = a - b;
        // L1 norm is an upper bound on Euclidean length and remains decimal/deterministic.
        return (Math.Abs(d.X) + Math.Abs(d.Y) + Math.Abs(d.Z)) * 0.5m;
    }
}

/// <summary>Physical weapon-to-named-body-zone contact from actual geometry.</summary>
public sealed record CombatNamedBodyContact(
    EntityId AttackerId,
    EntityId DefenderId,
    long ActionInstanceId,
    string WeaponPartId,
    string DefenderZoneId,
    CombatContactManifold Manifold,
    CombatContactKinematics? Kinematics = null)
{
    public decimal TimeFraction { get; init; }
}

public sealed record CombatNamedBodySeparation(
    string WeaponPartId, string DefenderZoneId, decimal SeparationDistanceMeters);

public static class CombatNamedBodyContactDetector
{
    public static IReadOnlyList<CombatNamedBodyContact> FindContacts(
        CombatScheduledActionSnapshot action,
        CombatWeaponCollisionProfile weaponProfile,
        CombatWeaponPose weaponPose,
        CombatantSpatialState attackerState,
        CombatBodyCollisionMap defenderMap,
        CombatantSpatialState defenderState)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(weaponProfile);
        ArgumentNullException.ThrowIfNull(weaponPose);
        ArgumentNullException.ThrowIfNull(attackerState);
        ArgumentNullException.ThrowIfNull(defenderMap);
        ArgumentNullException.ThrowIfNull(defenderState);
        if (action.CombatantId != attackerState.CombatantId)
            throw new ArgumentException("Action owner and attacker must match.", nameof(attackerState));
        if (attackerState.CombatantId == defenderState.CombatantId)
            throw new ArgumentException("A combatant cannot hit its own body map.", nameof(defenderState));
        if (action.Kind is not (CombatScheduledActionKind.Offensive or CombatScheduledActionKind.CombatArt))
            throw new ArgumentException("Only offensive actions can produce body contacts.", nameof(action));
        if (!action.Execution.IsHitboxActive)
            return Array.Empty<CombatNamedBodyContact>();

        var weapons = weaponProfile.ToWorldShapes(weaponPose, attackerState);
        var zones = defenderMap.ToWorldZones(defenderState);
        var contacts = new List<CombatNamedBodyContact>();
        for (var weaponIndex = 0; weaponIndex < weapons.Count; weaponIndex++)
        for (var zoneIndex = 0; zoneIndex < zones.Count; zoneIndex++)
        {
            if (!CombatGeometryQuery.Intersects(weapons[weaponIndex], zones[zoneIndex].Shape))
                continue;
            contacts.Add(new CombatNamedBodyContact(
                attackerState.CombatantId,
                defenderState.CombatantId,
                action.ActionInstanceId,
                weaponProfile.Parts[weaponIndex].Id,
                zones[zoneIndex].Id,
                CombatContactManifoldCalculator.Calculate(weapons[weaponIndex], zones[zoneIndex].Shape)));
        }
        return Array.AsReadOnly(contacts.ToArray());
    }
    /// <summary>Measures current surface gaps for contact-rearm tracking, including non-intersecting pairs.</summary>
    public static IReadOnlyList<CombatNamedBodySeparation> FindCurrentSeparations(
        CombatScheduledActionSnapshot action,
        CombatWeaponCollisionProfile weaponProfile,
        CombatWeaponPose weaponPose,
        CombatantSpatialState attackerState,
        CombatBodyCollisionMap defenderMap,
        CombatantSpatialState defenderState)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(weaponProfile);
        ArgumentNullException.ThrowIfNull(weaponPose);
        ArgumentNullException.ThrowIfNull(attackerState);
        ArgumentNullException.ThrowIfNull(defenderMap);
        ArgumentNullException.ThrowIfNull(defenderState);
        if (action.CombatantId != attackerState.CombatantId)
            throw new ArgumentException("Action owner and attacker must match.", nameof(attackerState));
        if (action.CombatantId == defenderState.CombatantId)
            throw new ArgumentException("A combatant cannot measure separation from its own body map.", nameof(defenderState));
        if (!action.Execution.IsHitboxActive)
            return Array.Empty<CombatNamedBodySeparation>();

        var weapons = weaponProfile.ToWorldShapes(weaponPose, attackerState);
        var zones = defenderMap.ToWorldZones(defenderState);
        var separations = new List<CombatNamedBodySeparation>();
        for (var weaponIndex = 0; weaponIndex < weapons.Count; weaponIndex++)
        for (var zoneIndex = 0; zoneIndex < zones.Count; zoneIndex++)
        {
            var manifold = CombatContactManifoldCalculator.Calculate(weapons[weaponIndex], zones[zoneIndex].Shape);
            separations.Add(new CombatNamedBodySeparation(
                weaponProfile.Parts[weaponIndex].Id,
                zones[zoneIndex].Id,
                manifold.SeparationDistanceMeters));
        }
        return Array.AsReadOnly(separations.ToArray());
    }

    /// <summary>
    /// Finds named contacts across one logical tick using exact authored endpoint
    /// poses and deterministic linear substeps. Rotation is not inferred between
    /// samples; only the authored endpoint geometry is swept.
    /// </summary>
    public static IReadOnlyList<CombatNamedBodyContact> FindSweptContacts(
        CombatScheduledActionSnapshot action,
        CombatWeaponCollisionProfile weaponProfile,
        CombatWeaponPose previousWeaponPose,
        CombatWeaponPose currentWeaponPose,
        CombatantSpatialState previousAttackerState,
        CombatantSpatialState currentAttackerState,
        CombatBodyCollisionMap defenderMap,
        CombatantSpatialState previousDefenderState,
        CombatantSpatialState currentDefenderState,
        decimal ticksPerSecond = 60m)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(weaponProfile);
        ArgumentNullException.ThrowIfNull(previousWeaponPose);
        ArgumentNullException.ThrowIfNull(currentWeaponPose);
        ArgumentNullException.ThrowIfNull(previousAttackerState);
        ArgumentNullException.ThrowIfNull(currentAttackerState);
        ArgumentNullException.ThrowIfNull(defenderMap);
        ArgumentNullException.ThrowIfNull(previousDefenderState);
        ArgumentNullException.ThrowIfNull(currentDefenderState);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ticksPerSecond);
        if (action.CombatantId != previousAttackerState.CombatantId ||
            action.CombatantId != currentAttackerState.CombatantId)
            throw new ArgumentException("Action owner and attacker snapshots must match.", nameof(currentAttackerState));
        if (action.CombatantId == currentDefenderState.CombatantId ||
            currentDefenderState.CombatantId != previousDefenderState.CombatantId)
            throw new ArgumentException("Defender snapshots must identify a distinct combatant.", nameof(currentDefenderState));
        if (!action.Execution.IsHitboxActive)
            return Array.Empty<CombatNamedBodyContact>();

        var previousWeapons = weaponProfile.ToWorldShapes(previousWeaponPose, previousAttackerState);
        var currentWeapons = weaponProfile.ToWorldShapes(currentWeaponPose, currentAttackerState);
        var previousZones = defenderMap.ToWorldZones(previousDefenderState);
        var currentZones = defenderMap.ToWorldZones(currentDefenderState);
        if (previousWeapons.Count != currentWeapons.Count || previousZones.Count != currentZones.Count ||
            previousZones.Where((zone, index) => zone.Id != currentZones[index].Id).Any())
            throw new InvalidOperationException("Weapon and body-zone topology cannot change during a logical tick.");

        var maximumDisplacementSquared = 0m;
        for (var index = 0; index < previousWeapons.Count; index++)
            maximumDisplacementSquared = Math.Max(maximumDisplacementSquared,
                EndpointDisplacementSquared(previousWeapons[index], currentWeapons[index]));

        // Relative sweep resolution must account for a moving target as well as
        // the weapon; otherwise a fast defender can cross a stationary blade unseen.
        for (var index = 0; index < previousZones.Count; index++)
            maximumDisplacementSquared = Math.Max(maximumDisplacementSquared,
                EndpointDisplacementSquared(previousZones[index].Shape, currentZones[index].Shape));

        var substeps = CalculateSubsteps(
            maximumDisplacementSquared,
            weaponProfile.SubstepThresholdMeters,
            weaponProfile.SubstepsPerTick);

        var contacts = new List<CombatNamedBodyContact>();
        for (var weaponIndex = 0; weaponIndex < previousWeapons.Count; weaponIndex++)
        for (var zoneIndex = 0; zoneIndex < previousZones.Count; zoneIndex++)
        {
            for (var step = 0; step <= substeps; step++)
            {
                var amount = (decimal)step / substeps;
                var weaponAtStep = InterpolateShape(previousWeapons[weaponIndex], currentWeapons[weaponIndex], amount);
                var zoneAtStep = InterpolateShape(previousZones[zoneIndex].Shape, currentZones[zoneIndex].Shape, amount);
                if (!CombatSpatialMap.MayOverlap(weaponAtStep, zoneAtStep) ||
                    !CombatGeometryQuery.Intersects(weaponAtStep, zoneAtStep))
                    continue;
                var manifold = CombatContactManifoldCalculator.Calculate(weaponAtStep, zoneAtStep);
                var weaponLocalPoint = CombatContactManifoldCalculator.GetLocalCenterlinePoint(
                    weaponProfile.Parts[weaponIndex].Shape, manifold.FirstShapeParameter);
                var bodyLocalPoint = CombatContactManifoldCalculator.GetLocalCenterlinePoint(
                    defenderMap.Zones[zoneIndex].Shape, manifold.SecondShapeParameter);
                var previousWeaponPoint = previousWeaponPose.ToWorldPose(previousAttackerState)
                    .TransformPoint(weaponLocalPoint);
                var currentWeaponPoint = currentWeaponPose.ToWorldPose(currentAttackerState)
                    .TransformPoint(weaponLocalPoint);
                var previousBodyPoint = CombatBodyCollisionMap.TransformLocalPoint(
                    bodyLocalPoint, previousDefenderState);
                var currentBodyPoint = CombatBodyCollisionMap.TransformLocalPoint(
                    bodyLocalPoint, currentDefenderState);
                var weaponPointVelocity = (currentWeaponPoint - previousWeaponPoint) * ticksPerSecond;
                var bodyPointVelocity = (currentBodyPoint - previousBodyPoint) * ticksPerSecond;
                var kinematics = CombatContactKinematicsCalculator.Calculate(
                    manifold, weaponPointVelocity, bodyPointVelocity);

                contacts.Add(new CombatNamedBodyContact(
                    action.CombatantId,
                    currentDefenderState.CombatantId,
                    action.ActionInstanceId,
                    weaponProfile.Parts[weaponIndex].Id,
                    currentZones[zoneIndex].Id,
                    manifold,
                    kinematics)
                {
                    TimeFraction = amount
                });
                break;
            }
        }
        return Array.AsReadOnly(contacts.ToArray());
    }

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

    private static decimal EndpointDisplacementSquared(ICombatCollisionShape previous, ICombatCollisionShape current)
    {
        return (previous, current) switch
        {
            (CombatSphere a, CombatSphere b) => DistanceSquared(a.Center, b.Center),
            (CombatCapsule a, CombatCapsule b) => Math.Max(
                DistanceSquared(a.Start, b.Start), DistanceSquared(a.End, b.End)),
            _ => throw new InvalidOperationException("Collision shape type cannot change during a tick.")
        };
    }

    private static ICombatCollisionShape InterpolateShape(
        ICombatCollisionShape previous, ICombatCollisionShape current, decimal amount)
    {
        return (previous, current) switch
        {
            (CombatSphere a, CombatSphere b) =>
                new CombatSphere(Lerp(a.Center, b.Center, amount), a.Radius),
            (CombatCapsule a, CombatCapsule b) =>
                new CombatCapsule(Lerp(a.Start, b.Start, amount), Lerp(a.End, b.End, amount), a.Radius),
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
