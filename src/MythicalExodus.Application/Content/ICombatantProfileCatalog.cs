using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Content;

/// <summary>Read-only catalog of validated, versioned combatant content profiles.</summary>
public interface ICombatantProfileCatalog
{
    IReadOnlyList<CombatantProfile> Profiles { get; }
    CombatantProfile? Find(ContentId id);
    CombatantProfile GetRequired(ContentId id);
}
