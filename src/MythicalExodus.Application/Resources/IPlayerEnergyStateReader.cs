using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Application.Resources;

/// <summary>
/// Read-only view of player energy state. All state transitions must pass through
/// an authorized application command rather than a public persistence repository.
/// </summary>
public interface IPlayerEnergyStateReader
{
    PlayerEnergyState? LoadEnergyState(EntityId playerId);
    IReadOnlyList<PlayerEnergyState> LoadAllEnergyStates();
}
