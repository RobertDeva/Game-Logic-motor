using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Enforces the longsword baseline rule: one resolved weapon impact per target
/// for each action instance. Entries are discarded when their action is no longer active.
/// </summary>
public sealed class CombatWeaponImpactLedger
{
    private readonly HashSet<(long ActionInstanceId, EntityId TargetId)> _resolved = [];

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
    }

    public void RemoveInactiveActions(IReadOnlySet<long> activeActionInstanceIds)
    {
        ArgumentNullException.ThrowIfNull(activeActionInstanceIds);
        _resolved.RemoveWhere(entry => !activeActionInstanceIds.Contains(entry.ActionInstanceId));
    }
}
