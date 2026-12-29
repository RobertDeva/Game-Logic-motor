using MythicalExodus.Application.Characters;
using MythicalExodus.Application.Economy;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Resources;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Player-domain repository backed exclusively by complete .sav transactions.
/// Repository mutations update the in-memory session; only an authorized rest
/// boundary or resolved-combat boundary publishes a durable snapshot.
/// </summary>
public sealed class JsonPlayerSaveStateStore :
    IPlayerCharacterRepository,
    ISoulWalletRepository,
    IPlayerEnergyStateRepository,
    IPlayerCombatSurvivalStateRepository,
    IPlayerSaveStateRestorer,
    IGameSaveLifecycle,
    IGameSaveTransactionStore,
    IPlayerSoulRewardTransactionStore,
    IPlayerCharacterCreationTransactionStore,
    IDisposable
{
    private readonly object _gate = new();
    private readonly SaveSlotId _slotId;
    private readonly ISaveTransactionStore _transactionStore;
    private readonly SaveSlotCommitCoordinator _commitCoordinator;
    private readonly IPlayerSaveSafetyAuthority _safetyAuthority;
    private readonly IPlayerSaveCombatLeaseStorage? _combatLeaseStorage;
    private bool _combatLeaseHeld;
    private readonly Dictionary<EntityId, PlayerCharacter> _characters = [];
    private readonly Dictionary<EntityId, SoulWallet> _wallets = [];
    private readonly Dictionary<EntityId, PlayerEnergyState> _energies = [];
    private readonly Dictionary<EntityId, PlayerCombatSurvivalState> _combatSurvival = [];
    private readonly Dictionary<Guid, SoulRewardReceipt> _soulRewardReceipts = [];
    private long? _revision;
    private bool _combatInProgress;

    public JsonPlayerSaveStateStore(
        ISaveTransactionStore transactionStore,
        SaveSlotId slotId,
        IPlayerSaveSafetyAuthority safetyAuthority,
        bool requireEmptySlot = false)
    {
        _transactionStore = transactionStore ?? throw new ArgumentNullException(nameof(transactionStore));
        _combatLeaseStorage = transactionStore as IPlayerSaveCombatLeaseStorage;
        if (string.IsNullOrWhiteSpace(slotId.Value))
            throw new ArgumentException("A valid save slot identifier is required.", nameof(slotId));
        _slotId = slotId;
        _safetyAuthority = safetyAuthority ?? throw new ArgumentNullException(nameof(safetyAuthority));

        var loader = new PlayerSaveSnapshotLoader(transactionStore);
        var snapshot = loader.LoadAsync(slotId).AsTask().GetAwaiter().GetResult();
        if (requireEmptySlot && snapshot is not null)
            throw new InvalidOperationException($"Target player save slot '{slotId.Value}' already exists; this operation requires an empty slot.");
        if (snapshot is not null)
        {
            _revision = snapshot.Revision;
            ReplaceAll(snapshot.Characters, snapshot.SoulWallets, snapshot.EnergyStates, snapshot.CombatSurvivalStates, snapshot.SoulRewardReceipts);
        }

        _commitCoordinator = new SaveSlotCommitCoordinator(
            transactionStore,
            new SaveSectionExportRegistry(new ISaveSectionExporter[]
            {
                PlayerSaveSectionCodec.CreateCharacterExporter(this),
                PlayerSaveSectionCodec.CreateSoulWalletExporter(this),
                PlayerSaveSectionCodec.CreateEnergyExporter(this),
                PlayerCombatSurvivalSectionCodec.CreateExporter(this),
                PlayerSaveSectionCodec.CreateSoulRewardReceiptExporter(LoadAllSoulRewardReceipts)
            }));
    }

    public bool IsCombatInProgress
    {
        get { lock (_gate) return _combatInProgress; }
    }

    public void BeginCombat()
    {
        lock (_gate)
        {
            if (_combatInProgress)
                throw new InvalidOperationException("A player-save combat boundary is already active.");
            _combatLeaseStorage?.AcquireCombatLease(_slotId);
            _combatLeaseHeld = _combatLeaseStorage is not null;
            _combatInProgress = true;
        }
    }

    public void CompleteCombat()
    {
        lock (_gate)
        {
            if (!_combatInProgress)
                throw new InvalidOperationException("There is no active player-save combat boundary to complete.");
            var decision = _safetyAuthority.EvaluateCombatCompletion();
            if (!decision.IsAuthorized)
                throw new InvalidOperationException(decision.Reason ?? "The host denied combat completion.");
            CommitSnapshot();
            _combatInProgress = false;
            ReleaseCombatLease();
        }
    }

    public void SaveAtRest()
    {
        lock (_gate)
        {
            if (_combatInProgress)
                throw new InvalidOperationException("A player snapshot cannot be committed during combat.");
            var decision = _safetyAuthority.EvaluateRestSave();
            if (!decision.IsAuthorized)
                throw new InvalidOperationException(decision.Reason ?? "The host denied the rest save.");
            CommitSnapshot();
        }
    }

    public bool TryCreatePlayerAggregate(
        PlayerCharacter character,
        SoulWallet soulWallet,
        PlayerEnergyState energyState)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(soulWallet);
        ArgumentNullException.ThrowIfNull(energyState);
        if (soulWallet.PlayerId != character.Id || energyState.PlayerId != character.Id ||
            character.Level != 1 || soulWallet.Revision != 0 || energyState.Revision != 0)
            throw new ArgumentException("A new player aggregate must share one identity and contain initial revision-zero records.");

        var classBaseline = PlayerClassDefaults.GetInitialAttributes(character.Class);
        if (character.InitialAttributes != classBaseline || character.Attributes != classBaseline)
            throw new ArgumentException("A newly created player must use the approved class baseline without permanent attribute increases.");

        var resourceStatistics = new DerivedStatisticsContractFactory()
            .Create(new DerivedStatisticsCalculator().Calculate(classBaseline))
            .Resources;
        var expectedEnergy = PlayerEnergyState.Create(character.Id, resourceStatistics);
        if (!HasSameInitialEnergyState(expectedEnergy, energyState))
            throw new ArgumentException("The initial energy state must exactly match the derived resource profile and initial unlocked/current-value rules.");

        lock (_gate)
        {
            if (_combatInProgress ||
                _characters.ContainsKey(character.Id) ||
                _wallets.ContainsKey(character.Id) ||
                _energies.ContainsKey(character.Id) ||
                _combatSurvival.ContainsKey(character.Id))
                return false;

            var storedCharacter = Clone(character);
            _characters.Add(character.Id, storedCharacter);
            _wallets.Add(soulWallet.PlayerId, soulWallet);
            _energies.Add(energyState.PlayerId, energyState);
            try
            {
                // Character identity, initial wallet and all six energy pools become
                // durable in one complete .sav snapshot or none of them do.
                CommitSnapshot();
                return true;
            }
            catch (InvalidOperationException exception) when (
                exception.Message.Contains("changed concurrently", StringComparison.Ordinal))
            {
                _characters.Remove(character.Id);
                _wallets.Remove(soulWallet.PlayerId);
                _energies.Remove(energyState.PlayerId);
                return false;
            }
            catch
            {
                _characters.Remove(character.Id);
                _wallets.Remove(soulWallet.PlayerId);
                _energies.Remove(energyState.PlayerId);
                throw;
            }
        }
    }

    public void Save(PlayerCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        lock (_gate) _characters[character.Id] = Clone(character);
    }

    public PlayerCharacter? Load(EntityId entityId)
    {
        if (entityId.IsEmpty) throw new ArgumentException("A valid character identifier is required.", nameof(entityId));
        lock (_gate) return _characters.TryGetValue(entityId, out var value) ? Clone(value) : null;
    }

    public IReadOnlyList<PlayerCharacter> LoadAll()
    {
        lock (_gate) return Array.AsReadOnly(_characters.Values.OrderBy(x => x.Id.Value).Select(Clone).ToArray());
    }

    public bool Delete(EntityId entityId)
    {
        if (entityId.IsEmpty) throw new ArgumentException("A valid character identifier is required.", nameof(entityId));
        lock (_gate)
        {
            if (!_characters.Remove(entityId))
                return false;

            // Player-owned records are one aggregate for snapshot integrity. Removing
            // the character must not leave orphaned wallet, energy, or survival sections.
            _wallets.Remove(entityId);
            _energies.Remove(entityId);
            _combatSurvival.Remove(entityId);
            return true;
        }
    }

    public void SaveWallet(SoulWallet wallet)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        lock (_gate) _wallets[wallet.PlayerId] = wallet;
    }

    public SoulWallet? LoadWallet(EntityId playerId)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate) return _wallets.GetValueOrDefault(playerId);
    }

    public IReadOnlyList<SoulWallet> LoadAllWallets()
    {
        lock (_gate) return Array.AsReadOnly(_wallets.Values.OrderBy(x => x.PlayerId.Value).ToArray());
    }

    public bool DeleteWallet(EntityId playerId)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate) return _wallets.Remove(playerId);
    }

    public IReadOnlyList<SoulRewardReceipt> LoadAllSoulRewardReceipts()
    {
        lock (_gate) return Array.AsReadOnly(_soulRewardReceipts.Values
            .OrderBy(receipt => receipt.ReceiptId).ToArray());
    }

    public bool TryCommitSoulReward(
        SoulWallet expectedWallet,
        SoulWallet updatedWallet,
        SoulRewardReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(expectedWallet);
        ArgumentNullException.ThrowIfNull(updatedWallet);
        ArgumentNullException.ThrowIfNull(receipt);
        if (receipt.PlayerId != expectedWallet.PlayerId ||
            updatedWallet.PlayerId != expectedWallet.PlayerId ||
            updatedWallet.Revision != checked(expectedWallet.Revision + 1) ||
            updatedWallet.Balance != checked(expectedWallet.Balance + receipt.Amount))
            throw new ArgumentException("A Soul reward transaction must credit its receipt amount to the same wallet and advance its revision exactly once.");

        lock (_gate)
        {
            if (_combatInProgress ||
                !_characters.ContainsKey(expectedWallet.PlayerId) ||
                !_wallets.TryGetValue(expectedWallet.PlayerId, out var current) ||
                current != expectedWallet ||
                _soulRewardReceipts.ContainsKey(receipt.ReceiptId) ||
                _soulRewardReceipts.Values.Any(existing => existing.RewardEventId == receipt.RewardEventId))
                return false;

            _wallets[updatedWallet.PlayerId] = updatedWallet;
            _soulRewardReceipts.Add(receipt.ReceiptId, receipt);
            try
            {
                CommitSnapshot();
                return true;
            }
            catch (InvalidOperationException exception) when (
                exception.Message.Contains("changed concurrently", StringComparison.Ordinal))
            {
                _wallets[expectedWallet.PlayerId] = expectedWallet;
                _soulRewardReceipts.Remove(receipt.ReceiptId);
                return false;
            }
            catch
            {
                _wallets[expectedWallet.PlayerId] = expectedWallet;
                _soulRewardReceipts.Remove(receipt.ReceiptId);
                throw;
            }
        }
    }

    public void SaveEnergyState(PlayerEnergyState energyState)
    {
        ArgumentNullException.ThrowIfNull(energyState);
        lock (_gate)
        {
            if (_energies.ContainsKey(energyState.PlayerId))
                throw new InvalidOperationException("An authoritative energy state already exists. Use TryUpdateEnergyState.");
            _energies.Add(energyState.PlayerId, energyState);
        }
    }

    public bool TryUpdateEnergyState(PlayerEnergyState expectedState, PlayerEnergyState updatedState)
    {
        ArgumentNullException.ThrowIfNull(expectedState);
        ArgumentNullException.ThrowIfNull(updatedState);
        if (expectedState.PlayerId != updatedState.PlayerId ||
            updatedState.Revision != checked(expectedState.Revision + 1))
            throw new ArgumentException("An energy transition must preserve player identity and advance its revision exactly once.");
        if (!HasSameEnergyProfile(expectedState, updatedState))
            throw new ArgumentException("An ordinary energy transition cannot change pool IDs or maxima.");
        lock (_gate)
        {
            if (!_energies.TryGetValue(expectedState.PlayerId, out var current) || current != expectedState)
                return false;
            _energies[updatedState.PlayerId] = updatedState;
            return true;
        }
    }

    public PlayerEnergyState? LoadEnergyState(EntityId playerId)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate) return _energies.GetValueOrDefault(playerId);
    }

    public IReadOnlyList<PlayerEnergyState> LoadAllEnergyStates()
    {
        lock (_gate) return Array.AsReadOnly(_energies.Values.OrderBy(x => x.PlayerId.Value).ToArray());
    }

    public bool DeleteEnergyState(EntityId playerId)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate) return _energies.Remove(playerId);
    }

    public void SaveCombatSurvivalState(PlayerCombatSurvivalState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        lock (_gate) _combatSurvival[state.PlayerId] = state;
    }

    public PlayerCombatSurvivalState? LoadCombatSurvivalState(EntityId playerId)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate) return _combatSurvival.GetValueOrDefault(playerId);
    }

    public IReadOnlyList<PlayerCombatSurvivalState> LoadAllCombatSurvivalStates()
    {
        lock (_gate) return Array.AsReadOnly(_combatSurvival.Values.OrderBy(x => x.PlayerId.Value).ToArray());
    }

    public bool DeleteCombatSurvivalState(EntityId playerId)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate) return _combatSurvival.Remove(playerId);
    }

    public void ReplaceAll(
        IReadOnlyList<PlayerCharacter> characters,
        IReadOnlyList<SoulWallet> soulWallets,
        IReadOnlyList<PlayerEnergyState> energyStates,
        IReadOnlyList<PlayerCombatSurvivalState> combatSurvivalStates) =>
        ReplaceAll(characters, soulWallets, energyStates, combatSurvivalStates, Array.Empty<SoulRewardReceipt>());

    public void ReplaceAll(
        IReadOnlyList<PlayerCharacter> characters,
        IReadOnlyList<SoulWallet> soulWallets,
        IReadOnlyList<PlayerEnergyState> energyStates,
        IReadOnlyList<PlayerCombatSurvivalState> combatSurvivalStates,
        IReadOnlyList<SoulRewardReceipt>? soulRewardReceipts)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(soulWallets);
        ArgumentNullException.ThrowIfNull(energyStates);
        ArgumentNullException.ThrowIfNull(combatSurvivalStates);
        soulRewardReceipts ??= Array.Empty<SoulRewardReceipt>();
        var newCharacters = characters.ToDictionary(x => x.Id, Clone);
        var newWallets = soulWallets.ToDictionary(x => x.PlayerId);
        var newEnergies = energyStates.ToDictionary(x => x.PlayerId);
        var newCombatSurvival = combatSurvivalStates.ToDictionary(x => x.PlayerId);
        var newRewardReceipts = soulRewardReceipts.ToDictionary(x => x.ReceiptId);
        if (newWallets.Keys.Any(id => !newCharacters.ContainsKey(id)) ||
            newEnergies.Keys.Any(id => !newCharacters.ContainsKey(id)) ||
            newCombatSurvival.Keys.Any(id => !newCharacters.ContainsKey(id)))
            throw new InvalidDataException("Every wallet, energy state and combat-survival state must belong to a restored player character.");

        lock (_gate)
        {
            _characters.Clear();
            foreach (var pair in newCharacters) _characters.Add(pair.Key, pair.Value);
            _wallets.Clear();
            foreach (var pair in newWallets) _wallets.Add(pair.Key, pair.Value);
            _energies.Clear();
            foreach (var pair in newEnergies) _energies.Add(pair.Key, pair.Value);
            _combatSurvival.Clear();
            foreach (var pair in newCombatSurvival) _combatSurvival.Add(pair.Key, pair.Value);
            _soulRewardReceipts.Clear();
            foreach (var pair in newRewardReceipts) _soulRewardReceipts.Add(pair.Key, pair.Value);
        }
    }

    public bool TryCommitPlayerProgression(
        PlayerCharacter expectedCharacter,
        PlayerCharacter updatedCharacter,
        SoulWallet expectedWallet,
        SoulWallet updatedWallet,
        CombatTemporalState expectedCombatant,
        CombatTemporalState updatedCombatant) =>
        TryCommitPlayerProgression(expectedCharacter, updatedCharacter, expectedWallet, updatedWallet,
            expectedCombatant, updatedCombatant, null, null);

    public bool TryCommitPlayerProgression(
        PlayerCharacter expectedCharacter,
        PlayerCharacter updatedCharacter,
        SoulWallet expectedWallet,
        SoulWallet updatedWallet,
        CombatTemporalState expectedCombatant,
        CombatTemporalState updatedCombatant,
        PlayerEnergyState? expectedEnergyState,
        PlayerEnergyState? updatedEnergyState)
    {
        ArgumentNullException.ThrowIfNull(expectedCharacter);
        ArgumentNullException.ThrowIfNull(updatedCharacter);
        ArgumentNullException.ThrowIfNull(expectedWallet);
        ArgumentNullException.ThrowIfNull(updatedWallet);
        ArgumentNullException.ThrowIfNull(expectedCombatant);
        ArgumentNullException.ThrowIfNull(updatedCombatant);
        if ((expectedEnergyState is null) != (updatedEnergyState is null))
            throw new ArgumentException("Expected and updated energy snapshots must be supplied together.");
        if (expectedCharacter.Id != updatedCharacter.Id ||
            expectedWallet.PlayerId != expectedCharacter.Id ||
            updatedWallet.PlayerId != expectedCharacter.Id ||
            expectedCombatant.EntityId != expectedCharacter.Id ||
            updatedCombatant.EntityId != expectedCharacter.Id ||
            updatedCombatant.Revision != checked(expectedCombatant.Revision + 1))
            throw new ArgumentException("Progression snapshots must preserve one player identity and advance combat revision once.");
        if (updatedCharacter.Class != expectedCharacter.Class ||
            updatedCharacter.InitialAttributes != expectedCharacter.InitialAttributes ||
            updatedCharacter.IsActive != expectedCharacter.IsActive ||
            !IsSingleAttributeIncrease(expectedCharacter.Attributes, updatedCharacter.Attributes))
            throw new ArgumentException("A progression transaction must preserve class, starting attributes and lifecycle, and increase exactly one permanent attribute by one point.");
        if (updatedWallet.Revision != checked(expectedWallet.Revision + 1) ||
            updatedWallet.Balance >= expectedWallet.Balance)
            throw new ArgumentException("A level-up transaction must debit the player's Soul wallet and advance its revision exactly once.");
        if (expectedEnergyState is not null &&
            (expectedEnergyState.PlayerId != expectedCharacter.Id ||
             updatedEnergyState!.PlayerId != expectedCharacter.Id ||
             updatedEnergyState.Revision != checked(expectedEnergyState.Revision + 1)))
            throw new ArgumentException("Energy progression snapshots must preserve player identity and advance revision once.");
        if (expectedEnergyState is not null &&
            !PreservesEnergyProgressionState(expectedEnergyState, updatedEnergyState!))
            throw new ArgumentException("Attribute progression may change energy maxima, but must preserve current energy amounts and specialization unlocks.");

        lock (_gate)
        {
            if (_combatInProgress ||
                !_safetyAuthority.EvaluateRestSave().IsAuthorized ||
                !_characters.TryGetValue(expectedCharacter.Id, out var character) || !HasSameCharacterState(character, expectedCharacter) ||
                !_wallets.TryGetValue(expectedWallet.PlayerId, out var wallet) || wallet != expectedWallet ||
                (expectedEnergyState is not null &&
                 (!_energies.TryGetValue(expectedEnergyState.PlayerId, out var energy) || energy != expectedEnergyState)))
                return false;

            var hadSurvival = _combatSurvival.TryGetValue(expectedCharacter.Id, out var oldSurvival);
            var survivalRevision = hadSurvival ? checked(oldSurvival!.Revision + 1) : 0;
            var updatedSurvival = new PlayerCombatSurvivalState(
                expectedCharacter.Id, updatedCombatant.Resources, survivalRevision);

            _characters[updatedCharacter.Id] = Clone(updatedCharacter);
            _wallets[updatedWallet.PlayerId] = updatedWallet;
            if (updatedEnergyState is not null)
                _energies[updatedEnergyState.PlayerId] = updatedEnergyState;
            _combatSurvival[updatedCharacter.Id] = updatedSurvival;

            try
            {
                CommitSnapshot();
                return true;
            }
            catch (InvalidOperationException exception) when (
                exception.Message.Contains("changed concurrently", StringComparison.Ordinal))
            {
                _characters[expectedCharacter.Id] = character;
                _wallets[expectedWallet.PlayerId] = wallet;
                if (expectedEnergyState is not null)
                    _energies[expectedEnergyState.PlayerId] = expectedEnergyState;
                if (hadSurvival) _combatSurvival[expectedCharacter.Id] = oldSurvival!;
                else _combatSurvival.Remove(expectedCharacter.Id);
                return false;
            }
            catch
            {
                _characters[expectedCharacter.Id] = character;
                _wallets[expectedWallet.PlayerId] = wallet;
                if (expectedEnergyState is not null)
                    _energies[expectedEnergyState.PlayerId] = expectedEnergyState;
                if (hadSurvival) _combatSurvival[expectedCharacter.Id] = oldSurvival!;
                else _combatSurvival.Remove(expectedCharacter.Id);
                throw;
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _combatInProgress = false;
            ReleaseCombatLease();
        }
    }

    private void ReleaseCombatLease()
    {
        if (!_combatLeaseHeld)
            return;
        _combatLeaseStorage!.ReleaseCombatLease(_slotId);
        _combatLeaseHeld = false;
    }

    private void CommitSnapshot()
    {
        var characterIds = _characters.Keys.ToHashSet();
        if (_wallets.Keys.Any(id => !characterIds.Contains(id)) ||
            _energies.Keys.Any(id => !characterIds.Contains(id)) ||
            _combatSurvival.Keys.Any(id => !characterIds.Contains(id)))
            throw new InvalidDataException("Every wallet, energy state and combat-survival state must belong to a player character before a snapshot can be committed.");

        var result = _commitCoordinator.CommitAtRevisionAsync(
            _slotId, PlayerSaveSnapshotLoader.GameId, "mythical-exodus-player", 1, _revision)
            .AsTask().GetAwaiter().GetResult();
        if (!result.IsCommitted)
            throw new InvalidOperationException(
                $"The player save slot changed concurrently (expected revision {_revision?.ToString() ?? "absent"}, current revision {result.NewRevision?.ToString() ?? "absent"}). Reload before saving again.");
        _revision = result.NewRevision;
    }

    private static bool HasSameInitialEnergyState(PlayerEnergyState expected, PlayerEnergyState actual) =>
        expected.PlayerId == actual.PlayerId &&
        expected.Revision == actual.Revision &&
        expected.Aura == actual.Aura &&
        expected.Mana == actual.Mana &&
        expected.Prana == actual.Prana &&
        expected.NaturalEnergy == actual.NaturalEnergy &&
        expected.NaturalEnergyUnlocked == actual.NaturalEnergyUnlocked &&
        expected.AstralPower == actual.AstralPower &&
        expected.AstralPowerUnlocked == actual.AstralPowerUnlocked &&
        expected.AbyssalEnergy == actual.AbyssalEnergy &&
        expected.AbyssalEnergyUnlocked == actual.AbyssalEnergyUnlocked;

    private static PlayerCharacter Clone(PlayerCharacter character) =>
        PlayerCharacter.Restore(character.Id, character.Class, character.InitialAttributes,
            character.Attributes, character.IsActive);

    private static bool IsSingleAttributeIncrease(CharacterAttributes expected, CharacterAttributes updated)
    {
        var totalIncrease = 0;
        foreach (var attribute in Enum.GetValues<CharacterAttribute>())
        {
            var increase = updated[attribute] - expected[attribute];
            if (increase is < 0 or > 1)
                return false;
            totalIncrease += increase;
        }
        return totalIncrease == 1;
    }

    private static bool HasSameCharacterState(PlayerCharacter first, PlayerCharacter second) =>
        first.Id == second.Id &&
        first.Class == second.Class &&
        first.InitialAttributes == second.InitialAttributes &&
        first.Attributes == second.Attributes &&
        first.IsActive == second.IsActive;

    private static bool PreservesEnergyProgressionState(PlayerEnergyState expected, PlayerEnergyState updated) =>
        expected.Aura.Id == updated.Aura.Id && expected.Aura.Current == updated.Aura.Current &&
        expected.Mana.Id == updated.Mana.Id && expected.Mana.Current == updated.Mana.Current &&
        expected.Prana.Id == updated.Prana.Id && expected.Prana.Current == updated.Prana.Current &&
        expected.NaturalEnergy.Id == updated.NaturalEnergy.Id &&
        expected.NaturalEnergy.Current == updated.NaturalEnergy.Current &&
        expected.NaturalEnergyUnlocked == updated.NaturalEnergyUnlocked &&
        expected.AstralPower.Id == updated.AstralPower.Id &&
        expected.AstralPower.Current == updated.AstralPower.Current &&
        expected.AstralPowerUnlocked == updated.AstralPowerUnlocked &&
        expected.AbyssalEnergy.Id == updated.AbyssalEnergy.Id &&
        expected.AbyssalEnergy.Current == updated.AbyssalEnergy.Current &&
        expected.AbyssalEnergyUnlocked == updated.AbyssalEnergyUnlocked;

    private static bool HasSameEnergyProfile(PlayerEnergyState expected, PlayerEnergyState updated) =>
        expected.Aura.Id == updated.Aura.Id && expected.Aura.Maximum == updated.Aura.Maximum &&
        expected.Mana.Id == updated.Mana.Id && expected.Mana.Maximum == updated.Mana.Maximum &&
        expected.Prana.Id == updated.Prana.Id && expected.Prana.Maximum == updated.Prana.Maximum &&
        expected.NaturalEnergy.Id == updated.NaturalEnergy.Id && expected.NaturalEnergy.Maximum == updated.NaturalEnergy.Maximum &&
        expected.AstralPower.Id == updated.AstralPower.Id && expected.AstralPower.Maximum == updated.AstralPower.Maximum &&
        expected.AbyssalEnergy.Id == updated.AbyssalEnergy.Id && expected.AbyssalEnergy.Maximum == updated.AbyssalEnergy.Maximum;
}
