using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>Stable identity for one physical pair of contacting weapon/body parts.</summary>
public sealed record CombatContactPair
{
    public CombatContactPair(
        long actionInstanceId,
        EntityId attackerId,
        EntityId defenderId,
        string weaponPartId,
        string defenderZoneId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(actionInstanceId);
        if (attackerId.IsEmpty || defenderId.IsEmpty || attackerId == defenderId)
            throw new ArgumentException("A contact pair requires two distinct valid combatants.");
        ArgumentException.ThrowIfNullOrWhiteSpace(weaponPartId);
        ArgumentException.ThrowIfNullOrWhiteSpace(defenderZoneId);
        ActionInstanceId = actionInstanceId;
        AttackerId = attackerId;
        DefenderId = defenderId;
        WeaponPartId = weaponPartId.Trim();
        DefenderZoneId = defenderZoneId.Trim();
    }

    public long ActionInstanceId { get; }
    public EntityId AttackerId { get; }
    public EntityId DefenderId { get; }
    public string WeaponPartId { get; }
    public string DefenderZoneId { get; }
}

public sealed record CombatContactRearmEntry(
    long ActionInstanceId, Guid AttackerId, Guid DefenderId, string WeaponPartId, string DefenderZoneId, bool IsArmed);
public sealed record CombatContactRearmSnapshot(IReadOnlyList<CombatContactRearmEntry> Entries);

/// <summary>
/// Tracks contact transitions independently from the damage ledger. A persistent
/// overlap is one contact; the pair rearms only after the measured geometric gap
/// reaches the approved 0.08 m separation.
/// </summary>
public sealed class CombatContactRearmTracker
{
    public const decimal RequiredSeparationMeters = 0.08m;

    private readonly Dictionary<CombatContactPair, bool> _armed = [];

    public event Action? StateChanged;

    public CombatContactRearmSnapshot CaptureState() => new(_armed
        .OrderBy(pair => pair.Key.ActionInstanceId)
        .ThenBy(pair => pair.Key.AttackerId.Value).ThenBy(pair => pair.Key.DefenderId.Value)
        .ThenBy(pair => pair.Key.WeaponPartId, StringComparer.Ordinal)
        .ThenBy(pair => pair.Key.DefenderZoneId, StringComparer.Ordinal)
        .Select(pair => new CombatContactRearmEntry(pair.Key.ActionInstanceId,
            pair.Key.AttackerId.Value, pair.Key.DefenderId.Value, pair.Key.WeaponPartId,
            pair.Key.DefenderZoneId, pair.Value)).ToArray());

    public static CombatContactRearmTracker RestoreState(CombatContactRearmSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var tracker = new CombatContactRearmTracker();
        foreach (var entry in snapshot.Entries)
        {
            var pair = new CombatContactPair(entry.ActionInstanceId, new EntityId(entry.AttackerId),
                new EntityId(entry.DefenderId), entry.WeaponPartId, entry.DefenderZoneId);
            if (!tracker._armed.TryAdd(pair, entry.IsArmed))
                throw new InvalidDataException("The persisted contact-rearm state contains duplicate pairs.");
        }
        return tracker;
    }

    public bool IsArmed(CombatContactPair pair)
    {
        ArgumentNullException.ThrowIfNull(pair);
        return !_armed.TryGetValue(pair, out var armed) || armed;
    }

    /// <summary>Returns true exactly once when an armed pair enters contact.</summary>
    public bool TryBeginContact(CombatContactPair pair)
    {
        ArgumentNullException.ThrowIfNull(pair);
        if (_armed.TryGetValue(pair, out var armed) && !armed)
            return false;
        _armed[pair] = false;
        StateChanged?.Invoke();
        return true;
    }

    /// <summary>Rearms a pair after its actual geometric separation reaches the baseline.</summary>
    public bool ObserveSeparation(CombatContactPair pair, decimal separationMeters)
    {
        ArgumentNullException.ThrowIfNull(pair);
        ArgumentOutOfRangeException.ThrowIfNegative(separationMeters);
        if (separationMeters < RequiredSeparationMeters)
            return false;
        _armed[pair] = true;
        StateChanged?.Invoke();
        return true;
    }

    public void RemoveInactiveActions(IReadOnlySet<long> activeActionInstanceIds)
    {
        ArgumentNullException.ThrowIfNull(activeActionInstanceIds);
        var removed = false;
        foreach (var pair in _armed.Keys.Where(pair => !activeActionInstanceIds.Contains(pair.ActionInstanceId)).ToArray())
            removed |= _armed.Remove(pair);
        if (removed)
            StateChanged?.Invoke();
    }
}
