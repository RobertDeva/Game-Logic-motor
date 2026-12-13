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
            CombatLocalSphere sphere => new CombatSphere(TransformPoint(sphere.Center, state), sphere.Radius),
            CombatLocalCapsule capsule => new CombatCapsule(
                TransformPoint(capsule.Start, state), TransformPoint(capsule.End, state), capsule.Radius),
            _ => throw new ArgumentException("Unsupported body-zone shape.", nameof(shape))
        };

    private static CombatVector3 TransformPoint(CombatVector3 local, CombatantSpatialState state) =>
        new(
            state.Position.X + (state.Facing.RightX * local.X) + (state.Facing.ForwardX * local.Z),
            state.Position.Y + local.Y,
            state.Position.Z + (state.Facing.RightZ * local.X) + (state.Facing.ForwardZ * local.Z));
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

    public IReadOnlyList<CombatSpatialCandidate> FindPotentialContacts(decimal maximumSeparationMeters = 0m)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumSeparationMeters);
        var ids = _entries.Keys.OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray();
        var candidates = new List<CombatSpatialCandidate>();
        for (var first = 0; first < ids.Length; first++)
        for (var second = first + 1; second < ids.Length; second++)
        {
            if (MayOverlap(_entries[ids[first]], _entries[ids[second]], maximumSeparationMeters))
                candidates.Add(new CombatSpatialCandidate(ids[first], ids[second]));
        }
        return Array.AsReadOnly(candidates.ToArray());
    }

    private static bool MayOverlap(
        IReadOnlyList<CombatWorldBodyCollisionZone> first,
        IReadOnlyList<CombatWorldBodyCollisionZone> second,
        decimal margin)
    {
        foreach (var a in first)
        foreach (var b in second)
        {
            var (centerA, radiusA) = BoundingSphere(a.Shape);
            var (centerB, radiusB) = BoundingSphere(b.Shape);
            var delta = centerA - centerB;
            var reach = radiusA + radiusB + margin;
            if ((delta.X * delta.X) + (delta.Y * delta.Y) + (delta.Z * delta.Z) <= reach * reach)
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
    CombatContactManifold Manifold);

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
}
