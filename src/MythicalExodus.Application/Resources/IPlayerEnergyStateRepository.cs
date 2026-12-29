using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Application.Resources;

public interface IPlayerEnergyStateRepository : IPlayerEnergyStateReader
{
    /// <summary>Creates the initial state for a player; later transitions must use compare-and-swap.</summary>
    void SaveEnergyState(PlayerEnergyState energyState);
    bool TryUpdateEnergyState(PlayerEnergyState expectedState, PlayerEnergyState updatedState);
    bool DeleteEnergyState(EntityId playerId);
}
