using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Application.Resources;

public interface IPlayerEnergyStateRepository
{
    void SaveEnergyState(PlayerEnergyState energyState);
    bool TryUpdateEnergyState(PlayerEnergyState expectedState, PlayerEnergyState updatedState);
    PlayerEnergyState? LoadEnergyState(EntityId playerId);
    IReadOnlyList<PlayerEnergyState> LoadAllEnergyStates();
    bool DeleteEnergyState(EntityId playerId);
}
