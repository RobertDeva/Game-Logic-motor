using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

public sealed record CombatWeaponImpactLedgerEntry(long ActionInstanceId, Guid TargetId);
public sealed record CombatWeaponImpactLedgerSnapshot(IReadOnlyList<CombatWeaponImpactLedgerEntry> Entries);

/// <summary>
/// Enforces the longsword baseline rule: one resolved weapon impact per target
/// for each action instance. Entries are discarded when their action is no longer active.
/// </summary>
public sealed class CombatWeaponImpactLedger
{
    private readonly HashSet<(long ActionInstanceId, EntityId TargetId)> _resolved = [];

    public event Action? StateChanged;

    public CombatWeaponImpactLedgerSnapshot CaptureState() => new(_resolved
        .OrderBy(entry => entry.ActionInstanceId).ThenBy(entry => entry.TargetId.Value)
        .Select(entry => new CombatWeaponImpactLedgerEntry(entry.ActionInstanceId, entry.TargetId.Value)).ToArray());

    public static CombatWeaponImpactLedger RestoreState(CombatWeaponImpactLedgerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var ledger = new CombatWeaponImpactLedger();
        foreach (var entry in snapshot.Entries)
        {
            if (entry.ActionInstanceId <= 0 || entry.TargetId == Guid.Empty ||
                !ledger._resolved.Add((entry.ActionInstanceId, new EntityId(entry.TargetId))))
                throw new InvalidDataException("The persisted weapon-impact ledger contains an invalid or duplicate entry.");
        }
        return ledger;
    }

    public bool HasResolvedImpact(long actionInstanceId, EntityId targetId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(actionInstanceId);
        if (targetId.IsEmpty)
            throw new ArgumentException("A valid target identifier is required.", nameof(targetId));
        return _resolved.Contains((actionInstanceId, targetId));
    }

    public void RecordImpact(long actionInstanceId, EntityId targetId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(actionInstanceId);
        if (targetId.IsEmpty)
            throw new ArgumentException("A valid target identifier is required.", nameof(targetId));
        if (!_resolved.Add((actionInstanceId, targetId)))
            throw new InvalidOperationException("A weapon action cannot resolve a second impact against the same target.");
        StateChanged?.Invoke();
    }

    public void RemoveInactiveActions(IReadOnlySet<long> activeActionInstanceIds)
    {
        ArgumentNullException.ThrowIfNull(activeActionInstanceIds);
        if (_resolved.RemoveWhere(entry => !activeActionInstanceIds.Contains(entry.ActionInstanceId)) > 0)
            StateChanged?.Invoke();
    }
}
