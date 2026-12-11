using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Durable event envelope committed with the impact state. Delivery is complete
/// only after eligibility and impact-event consumers have both accepted it.
/// </summary>
public sealed record CombatImpactOutboxEntry(
    Guid ImpactId,
    CombatImpactResolutionResult Resolution,
    IReadOnlyList<CombatantEligibilityUpdate> EligibilityUpdates);

public sealed record CombatantEligibilityUpdate(EntityId EntityId, bool IsEligible);
