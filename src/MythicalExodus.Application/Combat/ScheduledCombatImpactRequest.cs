using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Associates a prevalidated contact candidate with the scheduled offensive action
/// instance whose authored hitbox window must be active for the impact to resolve.
/// It may also carry the defender's Block intent for this exact simulation tick.
/// The caller remains responsible for establishing actual geometric contact.
/// </summary>
public sealed record ScheduledCombatImpactRequest
{
    public ScheduledCombatImpactRequest(
        long actionInstanceId,
        CombatImpactResolutionRequest impactRequest,
        CombatBlockInputIntent? defenderBlockIntent = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(actionInstanceId);
        ImpactRequest = impactRequest ?? throw new ArgumentNullException(nameof(impactRequest));
        ActionInstanceId = actionInstanceId;
        DefenderBlockIntent = defenderBlockIntent;
    }

    public long ActionInstanceId { get; }
    public CombatImpactResolutionRequest ImpactRequest { get; }
    /// <summary>Per-tick Block input intent for the defender, if the caller supplied one.</summary>
    public CombatBlockInputIntent? DefenderBlockIntent { get; }
}
