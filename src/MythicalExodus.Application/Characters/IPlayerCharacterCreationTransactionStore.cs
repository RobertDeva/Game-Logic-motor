using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Application.Characters;

/// <summary>
/// Atomic creation boundary for the initial player-owned aggregate. Implementations
/// must persist character identity, initial Soul wallet and derived energy pools together.
/// </summary>
public interface IPlayerCharacterCreationTransactionStore
{
    bool TryCreatePlayerAggregate(
        PlayerCharacter character,
        SoulWallet soulWallet,
        PlayerEnergyState energyState);
}
