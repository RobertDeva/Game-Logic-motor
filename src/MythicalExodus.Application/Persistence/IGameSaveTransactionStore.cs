using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Application.Combat;

namespace MythicalExodus.Application.Persistence;

/// <summary>
/// Atomic cross-domain save boundary for operations that change both a player
/// character's permanent attributes and that same entity's combat temporal state.
/// </summary>
public interface IGameSaveTransactionStore
{
    /// <summary>
    /// Commits the character, Soul wallet and combatant snapshots together. Returns false
    /// when any expected snapshot is stale; none of the three domains is changed on failure.
    /// </summary>
    bool TryCommitPlayerProgression(
        PlayerCharacter expectedCharacter,
        PlayerCharacter updatedCharacter,
        SoulWallet expectedWallet,
        SoulWallet updatedWallet,
        CombatTemporalState expectedCombatant,
        CombatTemporalState updatedCombatant);
}
