namespace MythicalExodus.Application.Persistence;

/// <summary>
/// Authorizes the durable player-save boundary around combat.
/// The implementation keeps combat mutations in memory until the encounter is
/// conclusively complete; interruption therefore leaves the previous safe save intact.
/// </summary>
public interface IGameSaveLifecycle
{
    bool IsCombatInProgress { get; }

    /// <summary>Begins an encounter and suspends durable writes.</summary>
    void BeginCombat();

    /// <summary>Commits the final resolved state and re-enables safe saves.</summary>
    void CompleteCombat();

    /// <summary>Commits the current state at a safe rest point outside combat.</summary>
    void SaveAtRest();
}
