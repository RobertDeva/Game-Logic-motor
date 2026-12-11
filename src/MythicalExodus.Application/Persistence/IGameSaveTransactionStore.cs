using MythicalExodus.Domain.Characters;
using MythicalExodus.Application.Combat;

namespace MythicalExodus.Application.Persistence;

/// <summary>
/// Atomic cross-domain save boundary for operations that change both a player
/// character's permanent attributes and that same entity's combat temporal state.
/// </summary>
public interface IGameSaveTransactionStore
{
    /// <summary>
    /// Commits the character snapshot and combatant state together. Returns false
    /// when either expected snapshot is stale; neither domain is changed on failure.
    /// </summary>
    bool TryCommitPlayerCharacterAndCombatant(
        PlayerCharacter expectedCharacter,
        PlayerCharacter updatedCharacter,
        CombatTemporalState expectedCombatant,
        CombatTemporalState updatedCombatant);
}
