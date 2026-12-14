namespace MythicalExodus.Application.Persistence;

/// <summary>
/// Controls when the current in-memory game state may become a durable save.
/// Combat mutations remain in memory until the encounter is completed.
/// </summary>
public interface IGameSaveLifecycle
{
    bool IsCombatInProgress { get; }

    /// <summary>Starts a combat session and suspends durable writes.</summary>
    void BeginCombat();

    /// <summary>Persists the final resolved state and re-enables safe writes.</summary>
    void CompleteCombat();

    /// <summary>Persists the current state at a safe rest point outside combat.</summary>
    void SaveAtRest();
}
