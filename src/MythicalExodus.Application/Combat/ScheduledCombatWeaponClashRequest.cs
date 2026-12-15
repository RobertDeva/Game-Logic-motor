using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>Pairs two concurrently scheduled weapon actions for temporal clash detection.</summary>
public sealed record ScheduledCombatWeaponClashRequest
{
    public ScheduledCombatWeaponClashRequest(
        EntityId firstCombatantId, long firstActionInstanceId,
        CombatWeaponCollisionProfile firstWeaponProfile, CombatWeaponPoseTrack firstPoseTrack,
        EntityId secondCombatantId, long secondActionInstanceId,
        CombatWeaponCollisionProfile secondWeaponProfile, CombatWeaponPoseTrack secondPoseTrack,
        bool firstAllowsBindContinuation = false, bool secondAllowsBindContinuation = false)
    {
        if (firstCombatantId == secondCombatantId)
            throw new ArgumentException("A weapon cannot clash with itself.", nameof(secondCombatantId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(firstActionInstanceId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(secondActionInstanceId);
        FirstCombatantId = firstCombatantId;
        FirstActionInstanceId = firstActionInstanceId;
        FirstWeaponProfile = firstWeaponProfile ?? throw new ArgumentNullException(nameof(firstWeaponProfile));
        FirstPoseTrack = firstPoseTrack ?? throw new ArgumentNullException(nameof(firstPoseTrack));
        SecondCombatantId = secondCombatantId;
        SecondActionInstanceId = secondActionInstanceId;
        SecondWeaponProfile = secondWeaponProfile ?? throw new ArgumentNullException(nameof(secondWeaponProfile));
        SecondPoseTrack = secondPoseTrack ?? throw new ArgumentNullException(nameof(secondPoseTrack));
        FirstAllowsBindContinuation = firstAllowsBindContinuation;
        SecondAllowsBindContinuation = secondAllowsBindContinuation;
    }

    public EntityId FirstCombatantId { get; }
    public long FirstActionInstanceId { get; }
    public CombatWeaponCollisionProfile FirstWeaponProfile { get; }
    public CombatWeaponPoseTrack FirstPoseTrack { get; }
    public EntityId SecondCombatantId { get; }
    public long SecondActionInstanceId { get; }
    public CombatWeaponCollisionProfile SecondWeaponProfile { get; }
    public CombatWeaponPoseTrack SecondPoseTrack { get; }
    public bool FirstAllowsBindContinuation { get; }
    public bool SecondAllowsBindContinuation { get; }
}