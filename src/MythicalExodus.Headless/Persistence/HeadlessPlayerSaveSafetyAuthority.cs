using MythicalExodus.Application.Persistence;

namespace MythicalExodus.Headless.Persistence;

/// <summary>
/// Host-owned facts required before a player-resumable save can be authorized.
/// Implementations must read authoritative world/encounter state, not UI flags.
/// </summary>
public interface IHeadlessPlayerSaveSafetyState
{
    bool IsEncounterResolved { get; }
    bool IsPlayerAtSafeRestPoint { get; }
    bool HasPendingWorldMutations { get; }
    string? UnsafeReason { get; }
}

/// <summary>
/// Concrete fail-closed safety authority for the headless host. It combines the
/// runtime combat boundary with authoritative world-state facts supplied by the
/// host's world simulation adapter.
/// </summary>
public sealed class HeadlessPlayerSaveSafetyAuthority : IPlayerSaveSafetyAuthority
{
    private readonly Func<bool> _isCombatInProgress;
    private readonly IHeadlessPlayerSaveSafetyState _worldState;

    public HeadlessPlayerSaveSafetyAuthority(
        Func<bool> isCombatInProgress,
        IHeadlessPlayerSaveSafetyState worldState)
    {
        _isCombatInProgress = isCombatInProgress ?? throw new ArgumentNullException(nameof(isCombatInProgress));
        _worldState = worldState ?? throw new ArgumentNullException(nameof(worldState));
    }

    public PlayerSaveAuthorizationDecision EvaluateCombatCompletion()
    {
        if (!_worldState.IsEncounterResolved)
            return PlayerSaveAuthorizationDecision.Rejected("The authoritative encounter state has not reached a resolved outcome.");
        if (_worldState.HasPendingWorldMutations)
            return PlayerSaveAuthorizationDecision.Rejected("World mutations produced by the encounter are still pending.");
        return PlayerSaveAuthorizationDecision.Authorized();
    }

    public PlayerSaveAuthorizationDecision EvaluateRestSave()
    {
        if (_isCombatInProgress())
            return PlayerSaveAuthorizationDecision.Rejected("A player save cannot be created while an encounter is active.");
        if (!_worldState.IsPlayerAtSafeRestPoint)
            return PlayerSaveAuthorizationDecision.Rejected("The player is not at an authoritative safe rest point.");
        if (_worldState.HasPendingWorldMutations)
            return PlayerSaveAuthorizationDecision.Rejected("World mutations are still pending and must be committed before saving.");
        if (!_worldState.IsEncounterResolved)
            return PlayerSaveAuthorizationDecision.Rejected(_worldState.UnsafeReason ??
                "The world has not confirmed a resolved encounter state.");
        return PlayerSaveAuthorizationDecision.Authorized();
    }
}
