using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Characters;

/// <summary>
/// Persistence boundary for the player-owned identity, class, original attribute
/// baseline, current permanent attributes and lifecycle state.
/// </summary>
public interface IPlayerCharacterRepository
{
    /// <summary>Atomically creates or replaces one character's complete persisted record.</summary>
    void Save(PlayerCharacter character);

    /// <summary>Returns null when the requested character has no persisted record.</summary>
    PlayerCharacter? Load(EntityId entityId);

    /// <summary>Loads all persisted characters in deterministic identity order.</summary>
    IReadOnlyList<PlayerCharacter> LoadAll();

    /// <summary>Deletes one persisted character record without mutating a live entity.</summary>
    bool Delete(EntityId entityId);
}
