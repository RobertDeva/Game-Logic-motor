using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Combat;

/// <summary>Weapon impact bound to an action instance and an exact-tick pose track.</summary>
public sealed record ScheduledCombatWeaponImpactRequest
{
    public ScheduledCombatWeaponImpactRequest(
        long actionInstanceId,
        CombatImpactResolutionRequest impactRequest,
        CombatWeaponCollisionProfile weaponProfile,
        CombatWeaponPoseTrack poseTrack,
        CombatCollisionProfile defenderProfile,
        CombatBlockInputIntent? defenderBlockIntent = null,
        CombatWeaponExecutionQualityResult? executionQuality = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(actionInstanceId);
        ImpactRequest = impactRequest ?? throw new ArgumentNullException(nameof(impactRequest));
        WeaponProfile = weaponProfile ?? throw new ArgumentNullException(nameof(weaponProfile));
        PoseTrack = poseTrack ?? throw new ArgumentNullException(nameof(poseTrack));
        DefenderProfile = defenderProfile ?? throw new ArgumentNullException(nameof(defenderProfile));
        if (impactRequest.Attacker.EntityId == impactRequest.Defender.EntityId)
            throw new ArgumentException("Attacker and defender must be different combatants.", nameof(impactRequest));

        ActionInstanceId = actionInstanceId;
        DefenderBlockIntent = defenderBlockIntent;
        ExecutionQuality = executionQuality;
    }

    public long ActionInstanceId { get; }
    public CombatBodyCollisionMap? DefenderBodyMap { get; private init; }
    public CombatImpactResolutionRequest ImpactRequest { get; }
    public CombatWeaponCollisionProfile WeaponProfile { get; }
    public CombatWeaponPoseTrack PoseTrack { get; }
    public CombatCollisionProfile DefenderProfile { get; }
    public CombatBlockInputIntent? DefenderBlockIntent { get; }
    public CombatWeaponExecutionQualityResult? ExecutionQuality { get; }

    public ScheduledCombatWeaponImpactRequest(
        long actionInstanceId,
        CombatImpactResolutionRequest impactRequest,
        CombatWeaponCollisionProfile weaponProfile,
        CombatWeaponPoseTrack poseTrack,
        CombatBodyCollisionMap defenderBodyMap,
        CombatBlockInputIntent? defenderBlockIntent = null,
        CombatWeaponExecutionQualityResult? executionQuality = null)
        : this(
            actionInstanceId,
            impactRequest,
            weaponProfile,
            poseTrack,
            new CombatCollisionProfile([]),
            defenderBlockIntent,
            executionQuality)
    {
        DefenderBodyMap = defenderBodyMap ?? throw new ArgumentNullException(nameof(defenderBodyMap));
    }

}
