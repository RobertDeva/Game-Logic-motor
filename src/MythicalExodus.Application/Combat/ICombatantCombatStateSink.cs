using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>Port to the authoritative combatant-state owner.</summary>
public interface ICombatantCombatStateSink
{
    void Update(EntityId entityId, CombatantResourceState resources, decimal impactDebt);
}
