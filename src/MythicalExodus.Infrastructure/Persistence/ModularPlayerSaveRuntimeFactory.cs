using MythicalExodus.Application.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>Creates the production modular player-save/runtime storage composition.</summary>
public static class ModularPlayerSaveRuntimeFactory
{
    public static ModularPlayerCombatRuntimeStore Open(
        string saveDirectory,
        string slotId,
        IPlayerSaveSafetyAuthority safetyAuthority)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(saveDirectory);
        ArgumentNullException.ThrowIfNull(safetyAuthority);
        var transactions = new JsonFileSaveTransactionStore(saveDirectory);
        if (string.IsNullOrWhiteSpace(slotId))
            throw new ArgumentException("A valid save slot identifier is required.", nameof(slotId));
        var playerStore = new JsonPlayerSaveStateStore(transactions, new SaveSlotId(slotId), safetyAuthority);
        return new ModularPlayerCombatRuntimeStore(playerStore);
    }
}
