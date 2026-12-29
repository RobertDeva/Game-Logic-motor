using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Application.Persistence;

/// <summary>
/// Atomic cross-domain save boundary for operations that change both a player
/// character's permanent attributes and that same entity's combat temporal state.
/// </summary>
public interface IGameSaveTransactionStore
{
    /// <summary>
    /// Commits character, Soul wallet, combatant survival and optional energy snapshots
    /// together. Returns false when authorization or any expected snapshot fails; no
    /// durable player domain is changed on failure.
    /// </summary>
    bool TryCommitPlayerProgression(
        PlayerCharacter expectedCharacter,
        PlayerCharacter updatedCharacter,
        SoulWallet expectedWallet,
        SoulWallet updatedWallet,
        CombatTemporalState expectedCombatant,
        CombatTemporalState updatedCombatant);

    /// <summary>Includes the player's energy pools in the same compare-and-swap save transaction.</summary>
    bool TryCommitPlayerProgression(
        PlayerCharacter expectedCharacter,
        PlayerCharacter updatedCharacter,
        SoulWallet expectedWallet,
        SoulWallet updatedWallet,
        CombatTemporalState expectedCombatant,
        CombatTemporalState updatedCombatant,
        PlayerEnergyState? expectedEnergyState,
        PlayerEnergyState? updatedEnergyState);
}
