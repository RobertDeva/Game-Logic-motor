using MythicalExodus.Application.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>Creates the production modular player-save/runtime storage composition.</summary>
public static class ModularPlayerSaveRuntimeFactory
{
    public static ModularPlayerCombatRuntimeStore Open(
        string saveDirectory,
        SaveSlotId slotId,
        IPlayerSaveSafetyAuthority safetyAuthority)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(saveDirectory);
        ArgumentNullException.ThrowIfNull(safetyAuthority);
        var transactions = new JsonFileSaveTransactionStore(saveDirectory);
        var playerStore = new JsonPlayerSaveStateStore(transactions, slotId, safetyAuthority);
        return new ModularPlayerCombatRuntimeStore(playerStore);
    }
}
