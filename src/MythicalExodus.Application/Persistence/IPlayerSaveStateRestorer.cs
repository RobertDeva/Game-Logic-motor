using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Application.Persistence;

/// <summary>
/// Atomic replacement boundary for restoring the player-owned domains from one
/// validated save snapshot. Implementations must validate the complete replacement
/// before publishing any of its records.
/// </summary>
public interface IPlayerSaveStateRestorer
{
    void ReplaceAll(
        IReadOnlyList<PlayerCharacter> characters,
        IReadOnlyList<SoulWallet> soulWallets,
        IReadOnlyList<PlayerEnergyState> energyStates,
        IReadOnlyList<PlayerCombatSurvivalState> combatSurvivalStates);
}
