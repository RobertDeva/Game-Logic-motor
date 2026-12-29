using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Resources;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>Fully decoded player-domain state prepared from one committed .sav snapshot.</summary>
public sealed record PlayerSaveStateSnapshot(
    SaveSlotId SlotId,
    string GameId,
    string SaveId,
    long Revision,
    IReadOnlyList<PlayerCharacter> Characters,
    IReadOnlyList<SoulWallet> SoulWallets,
    IReadOnlyList<PlayerEnergyState> EnergyStates,
    IReadOnlyList<PlayerCombatSurvivalState> CombatSurvivalStates,
    IReadOnlyList<SoulRewardReceipt> SoulRewardReceipts);

/// <summary>
/// Loads and validates every required player-owned section before exposing any
/// decoded state. Callers can therefore prepare a complete restore before applying
/// it through an atomic restorer.
/// </summary>
public sealed class PlayerSaveSnapshotLoader
{
    public const string GameId = "MythicalExodus";
    private readonly ISaveTransactionStore _store;

    public PlayerSaveSnapshotLoader(ISaveTransactionStore store) =>
        _store = store ?? throw new ArgumentNullException(nameof(store));

    public async ValueTask<PlayerSaveStateSnapshot?> LoadAsync(
        SaveSlotId slotId,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await _store.LoadAsync(slotId, cancellationToken).ConfigureAwait(false);
        if (snapshot is null) return null;
        if (!string.Equals(snapshot.GameId, GameId, StringComparison.Ordinal))
            throw new InvalidDataException($"Save slot '{slotId}' belongs to game '{snapshot.GameId}', not '{GameId}'.");

        var sections = snapshot.Sections.ToDictionary(section => section.SectionId, StringComparer.Ordinal);
        var required = new[]
        {
            PlayerSaveSectionCodec.CharacterSectionId,
            PlayerSaveSectionCodec.SoulWalletSectionId,
            PlayerSaveSectionCodec.EnergySectionId,
            PlayerCombatSurvivalSectionCodec.SectionId
        };
        foreach (var sectionId in required)
            if (!sections.ContainsKey(sectionId))
                throw new InvalidDataException($"The player save snapshot is missing required section '{sectionId}'.");

        // Decode every player-owned domain before returning. No repository is mutated here.
        var characters = PlayerSaveSectionCodec.ReadCharacters(sections[PlayerSaveSectionCodec.CharacterSectionId]);
        var wallets = PlayerSaveSectionCodec.ReadSoulWallets(sections[PlayerSaveSectionCodec.SoulWalletSectionId]);
        var energies = PlayerSaveSectionCodec.ReadEnergyStates(sections[PlayerSaveSectionCodec.EnergySectionId]);
        var combatSurvival = PlayerCombatSurvivalSectionCodec.Read(sections[PlayerCombatSurvivalSectionCodec.SectionId]);
        var rewardReceipts = sections.TryGetValue(PlayerSaveSectionCodec.SoulRewardReceiptsSectionId, out var receiptsSection)
            ? PlayerSaveSectionCodec.ReadSoulRewardReceipts(receiptsSection)
            : Array.Empty<SoulRewardReceipt>();

        var characterIds = characters.Select(character => character.Id).ToHashSet();
        if (wallets.Any(wallet => !characterIds.Contains(wallet.PlayerId)))
            throw new InvalidDataException("The save contains a Soul wallet without a matching player character.");
        if (energies.Any(state => !characterIds.Contains(state.PlayerId)))
            throw new InvalidDataException("The save contains an energy state without a matching player character.");
        if (combatSurvival.Any(state => !characterIds.Contains(state.PlayerId)))
            throw new InvalidDataException("The save contains a combat-survival state without a matching player character.");

        return new PlayerSaveStateSnapshot(
            snapshot.SlotId, snapshot.GameId, snapshot.SaveId, snapshot.Revision,
            characters, wallets, energies, combatSurvival, rewardReceipts);
    }
}
