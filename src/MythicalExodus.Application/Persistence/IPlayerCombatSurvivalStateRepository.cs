using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Persistence;

/// <summary>Player-owned Vitality and Posture state, independent of encounter metadata.</summary>
public interface IPlayerCombatSurvivalStateRepository
{
    void SaveCombatSurvivalState(PlayerCombatSurvivalState state);
    PlayerCombatSurvivalState? LoadCombatSurvivalState(EntityId playerId);
    IReadOnlyList<PlayerCombatSurvivalState> LoadAllCombatSurvivalStates();
    bool DeleteCombatSurvivalState(EntityId playerId);
}
