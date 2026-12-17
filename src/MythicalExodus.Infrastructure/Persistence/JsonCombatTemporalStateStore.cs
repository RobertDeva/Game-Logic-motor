using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using MythicalExodus.Application.Characters;
using MythicalExodus.Application.Economy;
using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Resources;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Transitional legacy file-backed store shared by player progression, combatant temporal
/// state, impact metadata and operational checkpoints. It preserves their historical atomic
/// document boundary; it is not the target player-save aggregate. Every mutation writes the
/// complete versioned document through a same-directory atomic replacement. An OS-exclusive
/// slot lease prevents concurrent writes during combat, and persisted revisions reject stale
/// JSON writers after the lease is released. Do not add new player-save section exporters here.
/// </summary>
public class JsonCombatTemporalStateStore : ICombatTemporalStateStore, IPlayerCharacterRepository, ISoulWalletRepository, IPlayerEnergyStateRepository, IGameSaveTransactionStore, ICombatRuntimeCheckpointStore, IGameSaveLifecycle, ICombatImpactLedgerSnapshotSource, IDisposable
{
    private const int CurrentSchemaVersion = 9;
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        options.Converters.Add(new EntityIdJsonConverter());
        options.Converters.Add(new ResourceIdJsonConverter());
        options.Converters.Add(new DamageTypeIdJsonConverter());
        return options;
    }

    private sealed class EntityIdJsonConverter : JsonConverter<EntityId>
    {
        public override EntityId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(reader.GetGuid());

        public override void Write(Utf8JsonWriter writer, EntityId value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }

    private sealed class ResourceIdJsonConverter : JsonConverter<ResourceId>
    {
        public override ResourceId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(reader.GetString() ?? throw new JsonException("A resource identifier cannot be null."));

        public override void Write(Utf8JsonWriter writer, ResourceId value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }

    private sealed class DamageTypeIdJsonConverter : JsonConverter<DamageTypeId>
    {
        public override DamageTypeId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(reader.GetString() ?? throw new JsonException("A damage type identifier cannot be null."));

        public override void Write(Utf8JsonWriter writer, DamageTypeId value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }


    private readonly object _gate = new();
    private readonly IGameSaveDocumentStorage _documentStorage;
    private readonly IGameSaveCombatLeaseStorage _combatLeaseStorage;
    private readonly bool _playerOnlyPersistence;
    private long _storageRevision;
    private readonly Dictionary<EntityId, CombatTemporalState> _states;
    private readonly HashSet<EntityId> _activeCombatants;
    private readonly HashSet<Guid> _committedImpactIds;
    private readonly Dictionary<Guid, string> _committedImpactFingerprints;
    private readonly List<CombatImpactOutboxEntry> _pendingImpactOutbox;
    private readonly Dictionary<EntityId, PlayerCharacter> _playerCharacters;
    private readonly Dictionary<EntityId, SoulWallet> _soulWallets;
    private readonly Dictionary<EntityId, PlayerEnergyState> _playerEnergyStates;
    private SimulationInstant _currentInstant;
    private decimal? _ticksPerSecond;
    private string? _runtimeCheckpointJson;
    private bool _combatInProgress;
    private bool _disposed;

    public JsonCombatTemporalStateStore(string filePath, bool playerOnlyPersistence = false)
        : this(new JsonFileGameSaveDocumentStorage(filePath), playerOnlyPersistence)
    {
    }

    protected JsonCombatTemporalStateStore(
        IGameSaveDocumentStorage documentStorage,
        bool playerOnlyPersistence = false)
    {
        _playerOnlyPersistence = playerOnlyPersistence;
        ArgumentNullException.ThrowIfNull(documentStorage);
        _documentStorage = documentStorage;
        _combatLeaseStorage = documentStorage as IGameSaveCombatLeaseStorage
            ?? throw new ArgumentException("The save document storage must support cross-instance combat leases.", nameof(documentStorage));
        var storedDocument = documentStorage.Read();
        _storageRevision = storedDocument.Revision;
        var loaded = Load(storedDocument.Json, _playerOnlyPersistence);
        if (storedDocument.Json is not null && storedDocument.Revision == 0)
            _storageRevision = documentStorage.Write(storedDocument.Json, expectedRevision: 0);
        _states = loaded.States;
        _activeCombatants = loaded.ActiveCombatants;
        _committedImpactIds = loaded.CommittedImpactIds;
        _committedImpactFingerprints = loaded.CommittedImpactFingerprints;
        _pendingImpactOutbox = loaded.PendingImpactOutbox;
        _playerCharacters = loaded.PlayerCharacters;
        _soulWallets = loaded.SoulWallets;
        _playerEnergyStates = loaded.PlayerEnergyStates;
        _currentInstant = loaded.CurrentInstant;
        _ticksPerSecond = loaded.TicksPerSecond;
        _runtimeCheckpointJson = loaded.RuntimeCheckpointJson;
    }

    public void Save(PlayerCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);

        lock (_gate)
        {
            var snapshot = ClonePlayerCharacter(character);
            var updated = new Dictionary<EntityId, PlayerCharacter>(_playerCharacters)
            {
                [snapshot.Id] = snapshot
            };

            Persist(
                _states,
                _activeCombatants,
                _currentInstant,
                _ticksPerSecond,
                playerCharacters: updated);
            _playerCharacters[snapshot.Id] = snapshot;
        }
    }

    public PlayerCharacter? Load(EntityId entityId)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A valid character identifier is required.", nameof(entityId));

        lock (_gate)
            return _playerCharacters.TryGetValue(entityId, out var character)
                ? ClonePlayerCharacter(character)
                : null;
    }

    public IReadOnlyList<PlayerCharacter> LoadAll()
    {
        lock (_gate)
            return Array.AsReadOnly(_playerCharacters.Values
                .OrderBy(character => character.Id.Value)
                .Select(ClonePlayerCharacter)
                .ToArray());
    }

    public bool Delete(EntityId entityId)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A valid character identifier is required.", nameof(entityId));

        lock (_gate)
        {
            if (!_playerCharacters.ContainsKey(entityId))
                return false;

            var updated = new Dictionary<EntityId, PlayerCharacter>(_playerCharacters);
            updated.Remove(entityId);
            Persist(
                _states,
                _activeCombatants,
                _currentInstant,
                _ticksPerSecond,
                playerCharacters: updated);
            _playerCharacters.Remove(entityId);
            return true;
        }
    }

    public void SaveWallet(SoulWallet wallet)
    {
        ArgumentNullException.ThrowIfNull(wallet);
        lock (_gate)
        {
            var updated = new Dictionary<EntityId, SoulWallet>(_soulWallets) { [wallet.PlayerId] = wallet };
            Persist(_states, _activeCombatants, _currentInstant, _ticksPerSecond, soulWallets: updated);
            _soulWallets[wallet.PlayerId] = wallet;
        }
    }

    public SoulWallet? LoadWallet(EntityId playerId)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate) return _soulWallets.GetValueOrDefault(playerId);
    }

    public IReadOnlyList<SoulWallet> LoadAllWallets()
    {
        lock (_gate) return Array.AsReadOnly(_soulWallets.Values.OrderBy(wallet => wallet.PlayerId.Value).ToArray());
    }

    public bool DeleteWallet(EntityId playerId)
    {
        if (playerId.IsEmpty) throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate)
        {
            if (!_soulWallets.ContainsKey(playerId)) return false;
            var updated = new Dictionary<EntityId, SoulWallet>(_soulWallets);
            updated.Remove(playerId);
            Persist(_states, _activeCombatants, _currentInstant, _ticksPerSecond, soulWallets: updated);
            _soulWallets.Remove(playerId);
            return true;
        }
    }

    public void SaveEnergyState(PlayerEnergyState energyState)
    {
        ArgumentNullException.ThrowIfNull(energyState);
        lock (_gate)
        {
            if (_playerEnergyStates.ContainsKey(energyState.PlayerId))
                throw new InvalidOperationException("An authoritative energy state already exists. Use TryUpdateEnergyState for revision-checked transitions.");

            var updated = new Dictionary<EntityId, PlayerEnergyState>(_playerEnergyStates)
            {
                [energyState.PlayerId] = energyState
            };
            Persist(_states, _activeCombatants, _currentInstant, _ticksPerSecond, playerEnergyStates: updated);
            _playerEnergyStates[energyState.PlayerId] = energyState;
        }
    }

    public bool TryUpdateEnergyState(PlayerEnergyState expectedState, PlayerEnergyState updatedState)
    {
        ArgumentNullException.ThrowIfNull(expectedState);
        ArgumentNullException.ThrowIfNull(updatedState);

        if (expectedState.PlayerId != updatedState.PlayerId)
            throw new ArgumentException("An energy-state update must preserve player identity.");
        if (updatedState.Revision != checked(expectedState.Revision + 1))
            throw new ArgumentException("An energy-state update must advance its revision exactly once.", nameof(updatedState));
        if (!HasSameEnergyProfile(expectedState, updatedState))
            throw new ArgumentException("An ordinary energy-state update cannot change pool identifiers or maxima; attribute progression owns reconfiguration.", nameof(updatedState));

        lock (_gate)
        {
            if (!_playerEnergyStates.TryGetValue(expectedState.PlayerId, out var current) ||
                current != expectedState)
                return false;

            var updated = new Dictionary<EntityId, PlayerEnergyState>(_playerEnergyStates)
            {
                [updatedState.PlayerId] = updatedState
            };
            Persist(_states, _activeCombatants, _currentInstant, _ticksPerSecond, playerEnergyStates: updated);
            _playerEnergyStates[updatedState.PlayerId] = updatedState;
            return true;
        }
    }

    private static bool HasSameEnergyProfile(PlayerEnergyState expected, PlayerEnergyState updated) =>
        expected.Aura.Id == updated.Aura.Id && expected.Aura.Maximum == updated.Aura.Maximum &&
        expected.Mana.Id == updated.Mana.Id && expected.Mana.Maximum == updated.Mana.Maximum &&
        expected.Prana.Id == updated.Prana.Id && expected.Prana.Maximum == updated.Prana.Maximum &&
        expected.NaturalEnergy.Id == updated.NaturalEnergy.Id && expected.NaturalEnergy.Maximum == updated.NaturalEnergy.Maximum &&
        expected.AstralPower.Id == updated.AstralPower.Id && expected.AstralPower.Maximum == updated.AstralPower.Maximum &&
        expected.AbyssalEnergy.Id == updated.AbyssalEnergy.Id && expected.AbyssalEnergy.Maximum == updated.AbyssalEnergy.Maximum;

    public PlayerEnergyState? LoadEnergyState(EntityId playerId)
    {
        if (playerId.IsEmpty)
            throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate)
            return _playerEnergyStates.GetValueOrDefault(playerId);
    }

    public IReadOnlyList<PlayerEnergyState> LoadAllEnergyStates()
    {
        lock (_gate)
            return Array.AsReadOnly(_playerEnergyStates.Values
                .OrderBy(state => state.PlayerId.Value)
                .ToArray());
    }

    public bool DeleteEnergyState(EntityId playerId)
    {
        if (playerId.IsEmpty)
            throw new ArgumentException("A valid player identifier is required.", nameof(playerId));
        lock (_gate)
        {
            if (!_playerEnergyStates.ContainsKey(playerId))
                return false;
            var updated = new Dictionary<EntityId, PlayerEnergyState>(_playerEnergyStates);
            updated.Remove(playerId);
            Persist(_states, _activeCombatants, _currentInstant, _ticksPerSecond, playerEnergyStates: updated);
            _playerEnergyStates.Remove(playerId);
            return true;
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
            throw new ArgumentException("A progression transaction must supply both expected and updated player energy snapshots, or neither.");
        if (expectedEnergyState is not null)
        {
            if (expectedEnergyState.PlayerId != expectedCharacter.Id ||
                updatedEnergyState!.PlayerId != expectedCharacter.Id)
                throw new ArgumentException("Player energy snapshots must belong to the player being progressed.");
            if (updatedEnergyState.Revision != checked(expectedEnergyState.Revision + 1))
                throw new ArgumentException("A progression transaction must advance the player energy revision exactly once.", nameof(updatedEnergyState));
            if (!HasEnergyMaxima(updatedEnergyState, updatedCombatant.ResourceStatistics))
                throw new ArgumentException("The updated player energy maxima must match the updated combatant resource-statistics contract.", nameof(updatedEnergyState));
        }

        if (expectedCharacter.Id != updatedCharacter.Id ||
            expectedWallet.PlayerId != expectedCharacter.Id ||
            updatedWallet.PlayerId != expectedCharacter.Id ||
            expectedCombatant.EntityId != expectedCharacter.Id ||
            updatedCombatant.EntityId != expectedCharacter.Id)
            throw new ArgumentException("A progression transaction must preserve one shared player identity across character, wallet and combat state.");

        if (updatedCombatant.Revision != checked(expectedCombatant.Revision + 1))
            throw new ArgumentException("A character/combatant transaction must advance the combat revision exactly once.", nameof(updatedCombatant));

        if (expectedCharacter.Class != updatedCharacter.Class ||
            expectedCharacter.InitialAttributes != updatedCharacter.InitialAttributes ||
            expectedCharacter.IsActive != updatedCharacter.IsActive)
            throw new ArgumentException("A progression transaction cannot change class, the original attribute baseline, or lifecycle state.", nameof(updatedCharacter));

        if (updatedCharacter.Level != expectedCharacter.Level + 1)
            throw new ArgumentException("A paid progression transaction must purchase exactly one attribute point.", nameof(updatedCharacter));

        if (updatedWallet.Revision != checked(expectedWallet.Revision + 1) ||
            updatedWallet.Balance >= expectedWallet.Balance)
            throw new ArgumentException("A progression transaction must debit the player's Soul wallet and advance its revision exactly once.", nameof(updatedWallet));

        foreach (var attribute in Enum.GetValues<CharacterAttribute>())
        {
            if (updatedCharacter.Attributes[attribute] < expectedCharacter.Attributes[attribute])
                throw new ArgumentException("A progression transaction cannot reduce a permanent character attribute.", nameof(updatedCharacter));
        }

        lock (_gate)
        {
            if (!_playerCharacters.TryGetValue(expectedCharacter.Id, out var currentCharacter) ||
                !HasSamePersistedCharacterState(currentCharacter, expectedCharacter))
                return false;

            if (!_soulWallets.TryGetValue(expectedWallet.PlayerId, out var currentWallet) ||
                currentWallet != expectedWallet)
                return false;

            if (!_states.TryGetValue(expectedCombatant.EntityId, out var currentCombatant) ||
                currentCombatant.Revision != expectedCombatant.Revision)
                return false;

            if (expectedEnergyState is null)
            {
                if (_playerEnergyStates.ContainsKey(expectedCharacter.Id))
                    return false;
            }
            else if (!_playerEnergyStates.TryGetValue(expectedCharacter.Id, out var currentEnergyState) ||
                     currentEnergyState != expectedEnergyState)
            {
                return false;
            }

            var updatedPlayers = new Dictionary<EntityId, PlayerCharacter>(_playerCharacters)
            {
                [updatedCharacter.Id] = ClonePlayerCharacter(updatedCharacter)
            };
            var updatedWallets = new Dictionary<EntityId, SoulWallet>(_soulWallets)
            {
                [updatedWallet.PlayerId] = updatedWallet
            };
            var updatedStates = new Dictionary<EntityId, CombatTemporalState>(_states)
            {
                [updatedCombatant.EntityId] = updatedCombatant
            };
            Dictionary<EntityId, PlayerEnergyState>? updatedEnergyStates = null;
            if (updatedEnergyState is not null)
            {
                updatedEnergyStates = new Dictionary<EntityId, PlayerEnergyState>(_playerEnergyStates)
                {
                    [updatedEnergyState.PlayerId] = updatedEnergyState
                };
            }

            Persist(
                updatedStates,
                _activeCombatants,
                _currentInstant,
                _ticksPerSecond,
                playerCharacters: updatedPlayers,
                soulWallets: updatedWallets,
                playerEnergyStates: updatedEnergyStates);

            _playerCharacters[updatedCharacter.Id] = updatedPlayers[updatedCharacter.Id];
            _soulWallets[updatedWallet.PlayerId] = updatedWallet;
            _states[updatedCombatant.EntityId] = updatedCombatant;
            if (updatedEnergyState is not null)
                _playerEnergyStates[updatedEnergyState.PlayerId] = updatedEnergyState;
            return true;
        }
    }

    private static bool HasEnergyMaxima(
        PlayerEnergyState energy,
        ResourceStatisticsContract statistics) =>
        energy.Aura.Maximum == statistics.MaximumAura.Value &&
        energy.Mana.Maximum == statistics.MaximumMana.Value &&
        energy.Prana.Maximum == statistics.MaximumPrana.Value &&
        energy.NaturalEnergy.Maximum == statistics.MaximumNaturalEnergy.Value &&
        energy.AstralPower.Maximum == statistics.MaximumAstralPower.Value &&
        energy.AbyssalEnergy.Maximum == statistics.MaximumAbyssalEnergy.Value;

    private static bool HasSamePersistedCharacterState(
        PlayerCharacter current,
        PlayerCharacter expected) =>
        current.Id == expected.Id &&
        current.Class == expected.Class &&
        current.InitialAttributes == expected.InitialAttributes &&
        current.Attributes == expected.Attributes &&
        current.IsActive == expected.IsActive;

    public decimal? TicksPerSecond
    {
        get
        {
            lock (_gate)
                return _ticksPerSecond;
        }
    }

    /// <summary>
    /// Binds this save to one simulation tick rate. A save cannot be reopened
    /// with a different rate because that would reinterpret elapsed logical ticks.
    /// </summary>
    public void ConfigureTickRate(decimal ticksPerSecond)
    {
        if (ticksPerSecond <= 0m)
            throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));

        lock (_gate)
        {
            if (_ticksPerSecond.HasValue)
            {
                if (_ticksPerSecond.Value != ticksPerSecond)
                    throw new InvalidOperationException(
                        $"The save uses { _ticksPerSecond.Value } ticks per second and cannot be opened at {ticksPerSecond}.");
                return;
            }

            Persist(_states, _activeCombatants, _currentInstant, ticksPerSecond);
            _ticksPerSecond = ticksPerSecond;
        }
    }

    public bool IsCombatInProgress
    {
        get
        {
            lock (_gate)
                return _combatInProgress;
        }
    }

    public void BeginCombat()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_combatInProgress)
                throw new InvalidOperationException("A combat session is already in progress.");
            if (_playerOnlyPersistence && _pendingImpactOutbox.Count > 0)
                throw new InvalidOperationException(
                    "A new encounter cannot begin while the previous encounter still has undelivered impact events.");
            if (_playerOnlyPersistence)
            {
                _committedImpactIds.Clear();
                _committedImpactFingerprints.Clear();
                _pendingImpactOutbox.Clear();
            }

            _combatLeaseStorage.AcquireCombatLease();
            _combatInProgress = true;
        }
    }

    public void CompleteCombat()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_combatInProgress)
                throw new InvalidOperationException("There is no combat session to complete.");

            if (_playerOnlyPersistence && _pendingImpactOutbox.Count > 0)
                throw new InvalidOperationException(
                    "Combat cannot complete while encounter impact events remain undelivered.");

            _combatInProgress = false;
            try
            {
                Persist(_states, _activeCombatants, _currentInstant, _ticksPerSecond);
                if (_playerOnlyPersistence)
                {
                    _committedImpactIds.Clear();
                    _committedImpactFingerprints.Clear();
                    _pendingImpactOutbox.Clear();
                }
                _combatLeaseStorage.ReleaseCombatLease();
            }
            catch
            {
                _combatInProgress = true;
                throw;
            }
        }
    }

    /// <summary>
    /// Ends this runtime without committing an active encounter. The operating-system
    /// lease is released, while the last durable safe snapshot remains unchanged.
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;

            _combatLeaseStorage.ReleaseCombatLease();
            _combatInProgress = false;
            _disposed = true;
        }
    }

    public void SaveAtRest()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_combatInProgress)
                throw new InvalidOperationException("A game save is not allowed while combat is in progress.");

            Persist(_states, _activeCombatants, _currentInstant, _ticksPerSecond);
        }
    }

    public string? LoadRuntimeCheckpoint()
    {
        lock (_gate)
            return _runtimeCheckpointJson;
    }

    public void SaveRuntimeCheckpoint(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        lock (_gate)
        {
            Persist(_states, _activeCombatants, _currentInstant, _ticksPerSecond, runtimeCheckpointJson: json);
            _runtimeCheckpointJson = json;
        }
    }

    public void SaveRuntimeCheckpoint(string json, SimulationInstant completedInstant)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        lock (_gate)
        {
            if (completedInstant.Tick < _currentInstant.Tick)
                throw new InvalidOperationException("A completed runtime checkpoint cannot move the logical clock backwards.");
            Persist(_states, _activeCombatants, completedInstant, _ticksPerSecond, runtimeCheckpointJson: json);
            _runtimeCheckpointJson = json;
            _currentInstant = completedInstant;
        }
    }

    public SimulationInstant CurrentInstant
    {
        get
        {
            lock (_gate)
                return _currentInstant;
        }
    }

    public void SetCurrentInstant(SimulationInstant instant)
    {
        lock (_gate)
        {
            if (instant.Tick < _currentInstant.Tick)
                throw new InvalidOperationException("The persisted combat clock cannot move backwards.");
            if (instant == _currentInstant)
                return;

            Persist(_states, _activeCombatants, instant, _ticksPerSecond);
            _currentInstant = instant;
        }
    }

    public IReadOnlyList<CombatTemporalState> GetAllCombatants()
    {
        lock (_gate)
        {
            return Array.AsReadOnly(_states.Values
                .OrderBy(state => state.EntityId.Value)
                .ToArray());
        }
    }

    public IReadOnlyList<CombatTemporalState> GetActiveCombatants()
    {
        lock (_gate)
        {
            return Array.AsReadOnly(_states.Values
                .Where(state => _activeCombatants.Contains(state.EntityId))
                .OrderBy(state => state.EntityId.Value)
                .ToArray());
        }
    }

    public bool TryGet(EntityId entityId, out CombatTemporalState? state)
    {
        lock (_gate)
            return _states.TryGetValue(entityId, out state);
    }

    public void Register(CombatTemporalState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        lock (_gate)
        {
            if (_states.ContainsKey(state.EntityId))
                throw new InvalidOperationException($"Combatant '{state.EntityId}' is already registered.");

            var updated = new Dictionary<EntityId, CombatTemporalState>(_states)
            {
                [state.EntityId] = state
            };
            var active = new HashSet<EntityId>(_activeCombatants) { state.EntityId };
            var currentInstant = state.LastProcessedAt.Tick > _currentInstant.Tick
                ? state.LastProcessedAt
                : _currentInstant;
            Persist(updated, active, currentInstant, _ticksPerSecond);
            _states.Add(state.EntityId, state);
            _activeCombatants.Add(state.EntityId);
            _currentInstant = currentInstant;
        }
    }

    public void SetActive(EntityId entityId, bool isActive, SimulationInstant currentInstant)
    {
        lock (_gate)
        {
            if (!_states.TryGetValue(entityId, out var current))
                throw new KeyNotFoundException(
                    $"Combatant '{entityId}' is not registered in the temporal state store.");

            if (isActive && currentInstant.Tick < current.LastProcessedAt.Tick)
                throw new InvalidOperationException("A combatant cannot be reactivated before its last processed instant.");

            var wasActive = _activeCombatants.Contains(entityId);
            if (wasActive == isActive)
                return;

            var updatedStates = new Dictionary<EntityId, CombatTemporalState>(_states);
            var updatedActive = new HashSet<EntityId>(_activeCombatants);

            if (isActive)
            {
                if (currentInstant.Tick < _currentInstant.Tick)
                    throw new InvalidOperationException("A combatant cannot be activated before the current logical instant.");

                updatedStates[entityId] = new CombatTemporalState(
                    current.EntityId,
                    current.Resources,
                    current.ResourceStatistics,
                    current.ImpactDebt,
                    current.DebtCapacity,
                    current.DebtDecayTimeSeconds,
                    currentInstant,
                    current.PressureReceivedSinceLastUpdate,
                    checked(current.Revision + 1));
                updatedActive.Add(entityId);
            }
            else
            {
                updatedStates[entityId] = new CombatTemporalState(
                    current.EntityId,
                    current.Resources,
                    current.ResourceStatistics,
                    current.ImpactDebt,
                    current.DebtCapacity,
                    current.DebtDecayTimeSeconds,
                    current.LastProcessedAt,
                    current.PressureReceivedSinceLastUpdate,
                    checked(current.Revision + 1));
                updatedActive.Remove(entityId);
            }

            var updatedInstant = isActive && currentInstant.Tick > _currentInstant.Tick
                ? currentInstant
                : _currentInstant;
            Persist(updatedStates, updatedActive, updatedInstant, _ticksPerSecond);
            _states[entityId] = updatedStates[entityId];
            if (isActive)
                _activeCombatants.Add(entityId);
            else
                _activeCombatants.Remove(entityId);
            _currentInstant = updatedInstant;
        }
    }

    public void Update(EntityId entityId, CombatantResourceState resources, decimal impactDebt) =>
        RecordImpact(entityId, resources, impactDebt, 0m);

    public void RecordImpact(
        EntityId entityId,
        CombatantResourceState resources,
        decimal impactDebt,
        decimal posturePressureApplied)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentOutOfRangeException.ThrowIfNegative(impactDebt);
        if (impactDebt > 1m)
            throw new ArgumentOutOfRangeException(nameof(impactDebt));
        ArgumentOutOfRangeException.ThrowIfNegative(posturePressureApplied);

        lock (_gate)
        {
            if (!_states.TryGetValue(entityId, out var current))
                throw new KeyNotFoundException(
                    $"Combatant '{entityId}' is not registered in the temporal state store.");

            var updatedState = new CombatTemporalState(
                current.EntityId,
                resources,
                current.ResourceStatistics,
                impactDebt,
                current.DebtCapacity,
                current.DebtDecayTimeSeconds,
                current.LastProcessedAt,
                current.PressureReceivedSinceLastUpdate || posturePressureApplied > 0m,
                checked(current.Revision + 1));

            var updated = new Dictionary<EntityId, CombatTemporalState>(_states)
            {
                [entityId] = updatedState
            };
            Persist(updated, _activeCombatants, _currentInstant, _ticksPerSecond);
            _states[entityId] = updatedState;
        }
    }

    public bool CommitImpactBatch(
        Guid impactId,
        IReadOnlyList<CombatantImpactStateMutation> mutations,
        CombatImpactResolutionResult resolution) =>
        CommitImpactBatch(impactId, mutations, resolution, ComputeImpactFingerprint(mutations, resolution));

    public bool CommitImpactBatch(
        Guid impactId,
        IReadOnlyList<CombatantImpactStateMutation> mutations,
        CombatImpactResolutionResult resolution,
        string requestFingerprint)
    {
        if (string.IsNullOrWhiteSpace(requestFingerprint))
            throw new ArgumentException("An impact request fingerprint is required.", nameof(requestFingerprint));
        if (impactId == Guid.Empty)
            throw new ArgumentException("An impact transaction requires a stable identifier.", nameof(impactId));
        ArgumentNullException.ThrowIfNull(mutations);
        ArgumentNullException.ThrowIfNull(resolution);
        if (mutations.Any(mutation => mutation is null))
            throw new ArgumentException("An impact batch cannot contain null mutations.", nameof(mutations));
        if (mutations.Select(mutation => mutation.EntityId).Distinct().Count() != mutations.Count)
            throw new ArgumentException("An impact batch can mutate each combatant at most once.", nameof(mutations));

        var fingerprint = requestFingerprint;
        lock (_gate)
        {
            if (_committedImpactIds.Contains(impactId))
            {
                if (!_committedImpactFingerprints.TryGetValue(impactId, out var committedFingerprint) ||
                    string.IsNullOrEmpty(committedFingerprint))
                    throw new InvalidOperationException(
                        "This ImpactId was committed by a legacy save without a payload fingerprint; replay cannot be verified safely.");
                if (!string.Equals(committedFingerprint, fingerprint, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "The ImpactId is already committed with different impact content.");
                return true;
            }

            var updatedStates = new Dictionary<EntityId, CombatTemporalState>(_states);
            foreach (var mutation in mutations)
            {
                if (!_states.TryGetValue(mutation.EntityId, out var current) ||
                    current.Revision != mutation.ExpectedRevision)
                    return false;
                ArgumentNullException.ThrowIfNull(mutation.Resources);
                ArgumentOutOfRangeException.ThrowIfNegative(mutation.ImpactDebt);
                if (mutation.ImpactDebt > 1m)
                    throw new ArgumentOutOfRangeException(nameof(mutations), "Impact Debt must be between zero and one.");
                ArgumentOutOfRangeException.ThrowIfNegative(mutation.PosturePressureApplied);

                updatedStates[mutation.EntityId] = current.WithImpact(
                    mutation.Resources,
                    mutation.ImpactDebt,
                    mutation.PosturePressureApplied);
            }

            var updatedImpactIds = new HashSet<Guid>(_committedImpactIds) { impactId };
            var updatedImpactFingerprints = new Dictionary<Guid, string>(_committedImpactFingerprints)
            {
                [impactId] = fingerprint
            };
            var updatedOutbox = new List<CombatImpactOutboxEntry>(_pendingImpactOutbox)
            {
                new CombatImpactOutboxEntry(
                    impactId,
                    resolution,
                    mutations.Select(mutation => new CombatantEligibilityUpdate(
                        mutation.EntityId,
                        mutation.MuertebenditaEligible)).ToArray())
            };
            Persist(updatedStates, _activeCombatants, _currentInstant, _ticksPerSecond, updatedImpactIds, updatedOutbox, committedImpactFingerprints: updatedImpactFingerprints);
            foreach (var pair in updatedStates)
            {
                if (!ReferenceEquals(_states[pair.Key], pair.Value))
                    _states[pair.Key] = pair.Value;
            }
            _committedImpactIds.Add(impactId);
            _committedImpactFingerprints[impactId] = fingerprint;
            _pendingImpactOutbox.Add(updatedOutbox[^1]);
            return true;
        }
    }

    public IReadOnlyList<CombatImpactReceipt> GetCommittedImpactReceipts()
    {
        lock (_gate)
            return Array.AsReadOnly(_committedImpactIds
                .OrderBy(id => id)
                .Select(id => new CombatImpactReceipt(
                    id,
                    _committedImpactFingerprints.TryGetValue(id, out var fingerprint) ? fingerprint : null))
                .ToArray());
    }

    public IReadOnlyList<CombatImpactOutboxEntry> GetPendingImpactOutbox()
    {
        lock (_gate)
            return Array.AsReadOnly(_pendingImpactOutbox.ToArray());
    }

    public bool MarkImpactOutboxDelivered(Guid impactId)
    {
        lock (_gate)
        {
            var index = _pendingImpactOutbox.FindIndex(entry => entry.ImpactId == impactId);
            if (index < 0)
                return false;

            var updatedOutbox = new List<CombatImpactOutboxEntry>(_pendingImpactOutbox);
            updatedOutbox.RemoveAt(index);
            Persist(_states, _activeCombatants, _currentInstant, _ticksPerSecond, _committedImpactIds, updatedOutbox);
            _pendingImpactOutbox.RemoveAt(index);
            return true;
        }
    }

    public bool TryCommit(CombatTemporalState expectedState, CombatTemporalState updatedState)
    {
        ArgumentNullException.ThrowIfNull(expectedState);
        ArgumentNullException.ThrowIfNull(updatedState);
        if (expectedState.EntityId != updatedState.EntityId)
            throw new ArgumentException("A temporal update cannot change combatant identity.", nameof(updatedState));
        if (updatedState.Revision != checked(expectedState.Revision + 1))
            throw new ArgumentException("A temporal update must advance the revision exactly once.", nameof(updatedState));

        lock (_gate)
        {
            if (!_states.TryGetValue(expectedState.EntityId, out var current) ||
                current.Revision != expectedState.Revision)
                return false;

            var updated = new Dictionary<EntityId, CombatTemporalState>(_states)
            {
                [updatedState.EntityId] = updatedState
            };
            Persist(updated, _activeCombatants, _currentInstant, _ticksPerSecond);
            _states[updatedState.EntityId] = updatedState;
            return true;
        }
    }

    private static (
        Dictionary<EntityId, CombatTemporalState> States,
        HashSet<EntityId> ActiveCombatants,
        HashSet<Guid> CommittedImpactIds,
        Dictionary<Guid, string> CommittedImpactFingerprints,
        List<CombatImpactOutboxEntry> PendingImpactOutbox,
        Dictionary<EntityId, PlayerCharacter> PlayerCharacters,
        Dictionary<EntityId, SoulWallet> SoulWallets,
        Dictionary<EntityId, PlayerEnergyState> PlayerEnergyStates,
        SimulationInstant CurrentInstant,
        decimal? TicksPerSecond,
        string? RuntimeCheckpointJson) Load(string? json)
    {
        if (json is null)
            return (new Dictionary<EntityId, CombatTemporalState>(), [], [], [], [], [], [], [], SimulationInstant.Zero, null, null);

        var document = JsonSerializer.Deserialize<PersistedDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("The combat temporal persistence document is empty or invalid.");

        if (document.SchemaVersion is not (1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or CurrentSchemaVersion))
            throw new InvalidDataException(
                $"Unsupported combat temporal persistence schema version '{document.SchemaVersion}'.");
        if (document.Combatants is null)
            throw new InvalidDataException("The combat temporal persistence document has no combatant collection.");

        var states = new Dictionary<EntityId, CombatTemporalState>();
        var activeCombatants = new HashSet<EntityId>();
        foreach (var item in document.Combatants)
        {
            if (item is null)
                throw new InvalidDataException("The combat temporal persistence document contains a null combatant.");

            var id = new EntityId(item.EntityId);
            var resources = RestoreResources(item.Resources);
            var statistics = RestoreStatistics(item.ResourceStatistics);
            var state = new CombatTemporalState(
                id,
                resources,
                statistics,
                item.ImpactDebt,
                item.DebtCapacity,
                item.DebtDecayTimeSeconds,
                new SimulationInstant(item.LastProcessedTick),
                item.PressureReceivedSinceLastUpdate,
                item.Revision);

            if (!states.TryAdd(id, state))
                throw new InvalidDataException($"Duplicate combatant identifier '{id}' in persistence document.");
            if (document.SchemaVersion == 1 || item.IsActive is null || item.IsActive.Value)
                activeCombatants.Add(id);
        }

        var playerCharacters = new Dictionary<EntityId, PlayerCharacter>();
        foreach (var item in document.PlayerCharacters ?? [])
        {
            if (item is null)
                throw new InvalidDataException("The game save document contains a null player-character record.");

            var character = RestorePlayerCharacter(item);
            if (!playerCharacters.TryAdd(character.Id, character))
                throw new InvalidDataException($"Duplicate player-character identifier '{character.Id}' in persistence document.");
        }

        var soulWallets = new Dictionary<EntityId, SoulWallet>();
        foreach (var item in document.SoulWallets ?? [])
        {
            if (item is null) throw new InvalidDataException("The game save document contains a null Soul wallet record.");
            SoulWallet wallet;
            try { wallet = SoulWallet.Restore(new EntityId(item.PlayerId), item.Balance, item.Revision); }
            catch (ArgumentException exception) { throw new InvalidDataException("A persisted Soul wallet violates domain invariants.", exception); }
            if (!soulWallets.TryAdd(wallet.PlayerId, wallet))
                throw new InvalidDataException($"Duplicate Soul wallet for player '{wallet.PlayerId}' in persistence document.");
        }

        var playerEnergyStates = new Dictionary<EntityId, PlayerEnergyState>();
        foreach (var item in document.PlayerEnergyStates ?? [])
        {
            if (item is null)
                throw new InvalidDataException("The game save document contains a null player energy-state record.");
            PlayerEnergyState energyState;
            try
            {
                energyState = PlayerEnergyState.Restore(
                    new EntityId(item.PlayerId),
                    item.Revision,
                    RestoreResource(item.Aura),
                    RestoreResource(item.Mana),
                    RestoreResource(item.Prana),
                    RestoreResource(item.NaturalEnergy),
                    item.NaturalEnergyUnlocked,
                    RestoreResource(item.AstralPower),
                    item.AstralPowerUnlocked,
                    RestoreResource(item.AbyssalEnergy),
                    item.AbyssalEnergyUnlocked);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("A persisted player energy state violates domain invariants.", exception);
            }
            if (!playerEnergyStates.TryAdd(energyState.PlayerId, energyState))
                throw new InvalidDataException($"Duplicate player energy state for '{energyState.PlayerId}' in persistence document.");
        }

        var committedImpactFingerprints = document.CommittedImpactFingerprints?.ToDictionary(item => item.ImpactId, item => item.Fingerprint)
            ?? new Dictionary<Guid, string>();
        foreach (var committedId in document.CommittedImpactIds ?? [])
            committedImpactFingerprints.TryAdd(committedId, string.Empty);

        if (playerOnlyPersistence)
        {
            // In the production player runtime, only a combatant with a corresponding
            // PlayerCharacter record is player-owned persistence. Enemy/NPC temporal
            // records from legacy documents are discarded on load.
            foreach (var enemyId in states.Keys.Where(id => !playerCharacters.ContainsKey(id)).ToArray())
                states.Remove(enemyId);
            activeCombatants.RemoveWhere(id => !playerCharacters.ContainsKey(id));

            // Encounter-local idempotency, pending deliveries and operational checkpoints
            // are never restored into a new player session.
            committedImpactFingerprints.Clear();
            var latestPlayerTick = states.Values.Select(state => state.LastProcessedAt.Tick)
                .DefaultIfEmpty(0L).Max();
            return (
                states,
                activeCombatants,
                [],
                [],
                [],
                playerCharacters,
                soulWallets,
                playerEnergyStates,
                new SimulationInstant(latestPlayerTick),
                document.SchemaVersion >= 3 ? document.TicksPerSecond : null,
                null);
        }

        var latestProcessedTick = states.Values.Select(state => state.LastProcessedAt.Tick).DefaultIfEmpty(0L).Max();
        var restoredTick = Math.Max(document.CurrentTick, latestProcessedTick);
        return (
            states,
            activeCombatants,
            document.CommittedImpactIds?.ToHashSet() ?? [],
            committedImpactFingerprints,
            document.PendingImpactOutbox?.ToList() ?? [],
            playerCharacters,
            soulWallets,
            playerEnergyStates,
            new SimulationInstant(restoredTick),
            document.SchemaVersion >= 3 ? document.TicksPerSecond : null,
            document.RuntimeCheckpointJson);
    }

    private void Persist(
        Dictionary<EntityId, CombatTemporalState> states,
        HashSet<EntityId> activeCombatants,
        SimulationInstant currentInstant,
        decimal? ticksPerSecond,
        IReadOnlyCollection<Guid>? committedImpactIds = null,
        IReadOnlyCollection<CombatImpactOutboxEntry>? pendingImpactOutbox = null,
        IReadOnlyDictionary<EntityId, PlayerCharacter>? playerCharacters = null,
        IReadOnlyDictionary<EntityId, SoulWallet>? soulWallets = null,
        IReadOnlyDictionary<EntityId, PlayerEnergyState>? playerEnergyStates = null,
        IReadOnlyDictionary<Guid, string>? committedImpactFingerprints = null,
        string? runtimeCheckpointJson = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var effectivePlayers = playerCharacters ?? _playerCharacters;
        var persistedStates = _playerOnlyPersistence
            ? states.Values.Where(state => effectivePlayers.ContainsKey(state.EntityId))
            : states.Values;
        var persistedActive = _playerOnlyPersistence
            ? activeCombatants.Where(effectivePlayers.ContainsKey).ToHashSet()
            : activeCombatants;
        var document = new PersistedDocument(
            CurrentSchemaVersion,
            currentInstant.Tick,
            ticksPerSecond,
            persistedStates
                .OrderBy(state => state.EntityId.Value)
                .Select(state => ToPersistedCombatant(state, persistedActive.Contains(state.EntityId)))
                .ToArray(),
            _playerOnlyPersistence ? [] : (committedImpactIds ?? _committedImpactIds).OrderBy(id => id).ToArray(),
            _playerOnlyPersistence ? [] : (pendingImpactOutbox ?? _pendingImpactOutbox).ToArray(),
            effectivePlayers.Values
                .OrderBy(character => character.Id.Value)
                .Select(ToPersistedPlayerCharacter)
                .ToArray(),
            (soulWallets ?? _soulWallets).Values
                .OrderBy(wallet => wallet.PlayerId.Value)
                .Select(ToPersistedSoulWallet)
                .ToArray(),
            (playerEnergyStates ?? _playerEnergyStates).Values
                .OrderBy(state => state.PlayerId.Value)
                .Select(ToPersistedPlayerEnergyState)
                .ToArray(),
            _playerOnlyPersistence ? [] : (committedImpactFingerprints ?? _committedImpactFingerprints).OrderBy(pair => pair.Key)
                .Select(pair => new PersistedImpactFingerprint(pair.Key, pair.Value)).ToArray(),
            _playerOnlyPersistence ? null : runtimeCheckpointJson ?? _runtimeCheckpointJson,
            checked(_storageRevision + 1));

        // During combat, authoritative mutations stay in memory. The last durable
        // document remains the most recent safe player snapshot; no combat checkpoint
        // or partial player state is written to the save slot.
        if (_combatInProgress)
            return;

        _storageRevision = _documentStorage.Write(
            JsonSerializer.Serialize(document, JsonOptions),
            _storageRevision);
    }

    private static PersistedPlayerCharacter ToPersistedPlayerCharacter(PlayerCharacter character) =>
        new(
            character.Id.Value,
            character.Class.ToString(),
            character.IsActive,
            ToPersistedAttributes(character.InitialAttributes),
            ToPersistedAttributes(character.Attributes));

    private static PersistedSoulWallet ToPersistedSoulWallet(SoulWallet wallet) =>
        new(wallet.PlayerId.Value, wallet.Balance, wallet.Revision);

    private static PersistedPlayerEnergyState ToPersistedPlayerEnergyState(PlayerEnergyState state) =>
        new(
            state.PlayerId.Value,
            state.Revision,
            ToPersistedResource(state.Aura),
            ToPersistedResource(state.Mana),
            ToPersistedResource(state.Prana),
            ToPersistedResource(state.NaturalEnergy),
            state.NaturalEnergyUnlocked,
            ToPersistedResource(state.AstralPower),
            state.AstralPowerUnlocked,
            ToPersistedResource(state.AbyssalEnergy),
            state.AbyssalEnergyUnlocked);

    private static PersistedAttributes ToPersistedAttributes(CharacterAttributes attributes) =>
        new(
            attributes.Vitality,
            attributes.Strength,
            attributes.Agility,
            attributes.Endurance,
            attributes.Willpower,
            attributes.Rupture,
            attributes.Dexterity,
            attributes.Harmony);

    private static CharacterAttributes RestoreAttributes(PersistedAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        return new CharacterAttributes(
            attributes.Vitality,
            attributes.Strength,
            attributes.Agility,
            attributes.Endurance,
            attributes.Willpower,
            attributes.Rupture,
            attributes.Dexterity,
            attributes.Harmony);
    }

    private static PlayerCharacter RestorePlayerCharacter(PersistedPlayerCharacter persisted)
    {
        if (!Enum.TryParse<PlayerClass>(persisted.PlayerClass, ignoreCase: false, out var playerClass) ||
            !Enum.IsDefined(playerClass))
            throw new InvalidDataException($"Unknown persisted player class '{persisted.PlayerClass}'.");

        try
        {
            return PlayerCharacter.Restore(
                new EntityId(persisted.EntityId),
                playerClass,
                RestoreAttributes(persisted.InitialAttributes),
                RestoreAttributes(persisted.Attributes),
                persisted.IsActive);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("A persisted player-character record violates domain invariants.", exception);
        }
    }

    private static PlayerCharacter ClonePlayerCharacter(PlayerCharacter character) =>
        PlayerCharacter.Restore(
            character.Id,
            character.Class,
            character.InitialAttributes,
            character.Attributes,
            character.IsActive);

    private static PersistedCombatant ToPersistedCombatant(CombatTemporalState state, bool isActive) =>
        new(
            state.EntityId.Value,
            new PersistedCombatantResources(
                state.Resources.Vitality.Bars.Select(ToPersistedResource).ToArray(),
                ToPersistedResource(state.Resources.Posture)),
            ToPersistedStatistics(state.ResourceStatistics),
            state.ImpactDebt,
            state.DebtCapacity,
            state.DebtDecayTimeSeconds,
            state.LastProcessedAt.Tick,
            state.PressureReceivedSinceLastUpdate,
            state.Revision,
            isActive);

    private static PersistedResource ToPersistedResource(ResourcePool resource) =>
        new(resource.Id.Value, resource.Current, resource.Maximum);

    private static CombatantResourceState RestoreResources(PersistedCombatantResources persisted)
    {
        ArgumentNullException.ThrowIfNull(persisted);
        if (persisted.VitalityBars is null)
            throw new InvalidDataException("A persisted combatant must contain its Vitality bar collection.");

        var vitality = new VitalityTrack(persisted.VitalityBars.Select(RestoreResource));
        var posture = RestoreResource(persisted.Posture);
        return new CombatantResourceState(vitality, posture);
    }

    private static ResourcePool RestoreResource(PersistedResource persisted)
    {
        ArgumentNullException.ThrowIfNull(persisted);
        return new ResourcePool(new ResourceId(persisted.Id), persisted.Current, persisted.Maximum);
    }

    private static PersistedResourceStatistics ToPersistedStatistics(ResourceStatisticsContract statistics) =>
        new(
            statistics.MaximumVitality.Value,
            statistics.MaximumPosture.Value,
            statistics.PostureRecoveryRate.Value,
            statistics.MaximumAura.Value,
            statistics.MaximumMana.Value,
            statistics.MaximumPrana.Value,
            statistics.MaximumNaturalEnergy.Value,
            statistics.MaximumAstralPower.Value,
            statistics.MaximumAbyssalEnergy.Value);

    private static ResourceStatisticsContract RestoreStatistics(PersistedResourceStatistics statistics)
    {
        ArgumentNullException.ThrowIfNull(statistics);
        return new ResourceStatisticsContract(
            new DerivedValue<VitalityPointsUnit>(statistics.MaximumVitality),
            new DerivedValue<PosturePointsUnit>(statistics.MaximumPosture),
            new DerivedValue<PercentPerSecondUnit>(statistics.PostureRecoveryRate),
            new DerivedValue<EnergyUnitsUnit>(statistics.MaximumAura),
            new DerivedValue<EnergyUnitsUnit>(statistics.MaximumMana),
            new DerivedValue<EnergyUnitsUnit>(statistics.MaximumPrana),
            new DerivedValue<EnergyUnitsUnit>(statistics.MaximumNaturalEnergy),
            new DerivedValue<EnergyUnitsUnit>(statistics.MaximumAstralPower),
            new DerivedValue<EnergyUnitsUnit>(statistics.MaximumAbyssalEnergy));
    }

    private static string ComputeImpactFingerprint(
        IReadOnlyList<CombatantImpactStateMutation> mutations,
        CombatImpactResolutionResult resolution)
    {
        var canonical = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Mutations = mutations.OrderBy(mutation => mutation.EntityId.Value).ToArray(),
            Resolution = resolution
        }, JsonOptions);
        return Convert.ToHexString(SHA256.HashData(canonical));
    }

    private sealed record PersistedImpactFingerprint(Guid ImpactId, string Fingerprint);

    private sealed record PersistedDocument(
        int SchemaVersion,
        long CurrentTick,
        decimal? TicksPerSecond,
        PersistedCombatant[] Combatants,
        Guid[]? CommittedImpactIds = null,
        CombatImpactOutboxEntry[]? PendingImpactOutbox = null,
        PersistedPlayerCharacter[]? PlayerCharacters = null,
        PersistedSoulWallet[]? SoulWallets = null,
        PersistedPlayerEnergyState[]? PlayerEnergyStates = null,
        PersistedImpactFingerprint[]? CommittedImpactFingerprints = null,
        string? RuntimeCheckpointJson = null,
        long StorageRevision = 0);

    private sealed record PersistedCombatant(
        Guid EntityId,
        PersistedCombatantResources Resources,
        PersistedResourceStatistics ResourceStatistics,
        decimal ImpactDebt,
        decimal DebtCapacity,
        decimal DebtDecayTimeSeconds,
        long LastProcessedTick,
        bool PressureReceivedSinceLastUpdate,
        long Revision,
        bool? IsActive = null);

    private sealed record PersistedCombatantResources(
        PersistedResource[] VitalityBars,
        PersistedResource Posture);

    private sealed record PersistedResource(string Id, decimal Current, decimal Maximum);

    private sealed record PersistedPlayerCharacter(
        Guid EntityId,
        string PlayerClass,
        bool IsActive,
        PersistedAttributes InitialAttributes,
        PersistedAttributes Attributes);

    private sealed record PersistedSoulWallet(Guid PlayerId, long Balance, long Revision);

    private sealed record PersistedPlayerEnergyState(
        Guid PlayerId,
        long Revision,
        PersistedResource Aura,
        PersistedResource Mana,
        PersistedResource Prana,
        PersistedResource NaturalEnergy,
        bool NaturalEnergyUnlocked,
        PersistedResource AstralPower,
        bool AstralPowerUnlocked,
        PersistedResource AbyssalEnergy,
        bool AbyssalEnergyUnlocked);

    private sealed record PersistedAttributes(
        int Vitality,
        int Strength,
        int Agility,
        int Endurance,
        int Willpower,
        int Rupture,
        int Dexterity,
        int Harmony);

    private sealed record PersistedResourceStatistics(
        decimal MaximumVitality,
        decimal MaximumPosture,
        decimal PostureRecoveryRate,
        decimal MaximumAura,
        decimal MaximumMana,
        decimal MaximumPrana,
        decimal MaximumNaturalEnergy,
        decimal MaximumAstralPower,
        decimal MaximumAbyssalEnergy);
}
