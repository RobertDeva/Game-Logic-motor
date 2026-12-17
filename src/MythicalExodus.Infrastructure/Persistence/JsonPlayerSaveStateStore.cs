using MythicalExodus.Application.Characters;
using MythicalExodus.Application.Economy;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Resources;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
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
    IGameSaveLifecycle
{
    private readonly object _gate = new();
    private readonly SaveSlotId _slotId;
    private readonly ISaveTransactionStore _transactionStore;
    private readonly SaveSlotCommitCoordinator _commitCoordinator;
    private readonly IPlayerSaveSafetyAuthority _safetyAuthority;
    private readonly Dictionary<EntityId, PlayerCharacter> _characters = [];
    private readonly Dictionary<EntityId, SoulWallet> _wallets = [];
    private readonly Dictionary<EntityId, PlayerEnergyState> _energies = [];
    private readonly Dictionary<EntityId, PlayerCombatSurvivalState> _combatSurvival = [];
    private long? _revision;
    private bool _combatInProgress;

    public JsonPlayerSaveStateStore(
        ISaveTransactionStore transactionStore,
        SaveSlotId slotId,
        IPlayerSaveSafetyAuthority safetyAuthority)
    {
        _transactionStore = transactionStore ?? throw new ArgumentNullException(nameof(transactionStore));
        if (string.IsNullOrWhiteSpace(slotId.Value))
            throw new ArgumentException("A valid save slot identifier is required.", nameof(slotId));
        _slotId = slotId;
        _safetyAuthority = safetyAuthority ?? throw new ArgumentNullException(nameof(safetyAuthority));

        var loader = new PlayerSaveSnapshotLoader(transactionStore);
        var snapshot = loader.LoadAsync(slotId).AsTask().GetAwaiter().GetResult();
        if (snapshot is not null)
        {
            _revision = snapshot.Revision;
            ReplaceAll(snapshot.Characters, snapshot.SoulWallets, snapshot.EnergyStates, snapshot.CombatSurvivalStates);
        }

        _commitCoordinator = new SaveSlotCommitCoordinator(
            transactionStore,
            new SaveSectionExportRegistry(new ISaveSectionExporter[]
            {
                PlayerSaveSectionCodec.CreateCharacterExporter(this),
                PlayerSaveSectionCodec.CreateSoulWalletExporter(this),
                PlayerSaveSectionCodec.CreateEnergyExporter(this),
                PlayerCombatSurvivalSectionCodec.CreateExporter(this)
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
        lock (_gate) return _characters.Remove(entityId);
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
        IReadOnlyList<PlayerCombatSurvivalState> combatSurvivalStates)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(soulWallets);
        ArgumentNullException.ThrowIfNull(energyStates);
        ArgumentNullException.ThrowIfNull(combatSurvivalStates);
        var newCharacters = characters.ToDictionary(x => x.Id, Clone);
        var newWallets = soulWallets.ToDictionary(x => x.PlayerId);
        var newEnergies = energyStates.ToDictionary(x => x.PlayerId);
        var newCombatSurvival = combatSurvivalStates.ToDictionary(x => x.PlayerId);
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
        }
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

    private static PlayerCharacter Clone(PlayerCharacter character) =>
        PlayerCharacter.Restore(character.Id, character.Class, character.InitialAttributes,
            character.Attributes, character.IsActive);

    private static bool HasSameEnergyProfile(PlayerEnergyState expected, PlayerEnergyState updated) =>
        expected.Aura.Id == updated.Aura.Id && expected.Aura.Maximum == updated.Aura.Maximum &&
        expected.Mana.Id == updated.Mana.Id && expected.Mana.Maximum == updated.Mana.Maximum &&
        expected.Prana.Id == updated.Prana.Id && expected.Prana.Maximum == updated.Prana.Maximum &&
        expected.NaturalEnergy.Id == updated.NaturalEnergy.Id && expected.NaturalEnergy.Maximum == updated.NaturalEnergy.Maximum &&
        expected.AstralPower.Id == updated.AstralPower.Id && expected.AstralPower.Maximum == updated.AstralPower.Maximum &&
        expected.AbyssalEnergy.Id == updated.AbyssalEnergy.Id && expected.AbyssalEnergy.Maximum == updated.AbyssalEnergy.Maximum;
}
