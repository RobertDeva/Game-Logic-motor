using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Complete request for a geometry-authoritative scheduled impact.
/// Profiles are evaluated against the runtime's spatial states after the requested
/// logical time advance, not against stale caller-provided positions.
/// </summary>
public sealed record ScheduledCombatGeometryImpactRequest
{
    public ScheduledCombatGeometryImpactRequest(
        long actionInstanceId,
        CombatImpactResolutionRequest impactRequest,
        CombatCollisionProfile attackerProfile,
        CombatCollisionProfile defenderProfile,
        CombatBlockInputIntent? defenderBlockIntent = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(actionInstanceId);
        ImpactRequest = impactRequest ?? throw new ArgumentNullException(nameof(impactRequest));
        AttackerProfile = attackerProfile ?? throw new ArgumentNullException(nameof(attackerProfile));
        DefenderProfile = defenderProfile ?? throw new ArgumentNullException(nameof(defenderProfile));
        if (impactRequest.Attacker.EntityId == impactRequest.Defender.EntityId)
            throw new ArgumentException("Attacker and defender must be different combatants.", nameof(impactRequest));

        ActionInstanceId = actionInstanceId;
        DefenderBlockIntent = defenderBlockIntent;
    }

    public long ActionInstanceId { get; }
    public CombatImpactResolutionRequest ImpactRequest { get; }
    public CombatCollisionProfile AttackerProfile { get; }
    public CombatCollisionProfile DefenderProfile { get; }
    public CombatBlockInputIntent? DefenderBlockIntent { get; }
}
