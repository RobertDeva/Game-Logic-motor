using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Characters;
using MythicalExodus.Application.Economy;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Application.Resources;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Runtime composition for the modular player save. Combat execution state and
/// impact delivery live only in memory; player-owned repositories and lifecycle
/// commits are backed by one atomic .sav snapshot.
/// </summary>
public sealed class ModularPlayerCombatRuntimeStore :
    ICombatTemporalStateStore,
    IPlayerCharacterRepository,
    ISoulWalletRepository,
    IPlayerEnergyStateRepository,
    IPlayerCombatSurvivalStateRepository,
    IGameSaveLifecycle,
    IGameSaveTransactionStore,
    IPlayerSoulRewardTransactionStore,
    IPlayerCharacterCreationTransactionStore,
    ICombatRuntimeCheckpointStore,
    IDisposable
{
    private readonly object _gate = new();
    private readonly InMemoryCombatTemporalStateStore _combat = new();
    private readonly JsonPlayerSaveStateStore _player;
    private string? _runtimeCheckpoint;

    public ModularPlayerCombatRuntimeStore(JsonPlayerSaveStateStore playerStore) =>
        _player = playerStore ?? throw new ArgumentNullException(nameof(playerStore));

    public SimulationInstant CurrentInstant => _combat.CurrentInstant;
    public bool IsCombatInProgress => _player.IsCombatInProgress;

    public void SetCurrentInstant(SimulationInstant instant) { lock (_gate) _combat.SetCurrentInstant(instant); }
    public IReadOnlyList<CombatTemporalState> GetAllCombatants() { lock (_gate) return _combat.GetAllCombatants(); }
    public IReadOnlyList<CombatTemporalState> GetActiveCombatants() { lock (_gate) return _combat.GetActiveCombatants(); }
    public bool TryGet(EntityId id, out CombatTemporalState? state) { lock (_gate) return _combat.TryGet(id, out state); }
    public void Register(CombatTemporalState state) { lock (_gate) _combat.Register(state); }
    public void SetActive(EntityId id, bool active, SimulationInstant instant) { lock (_gate) _combat.SetActive(id, active, instant); }
    public void Update(EntityId id, CombatantResourceState resources, decimal debt) { lock (_gate) _combat.Update(id, resources, debt); }
    public void RecordImpact(EntityId id, CombatantResourceState resources, decimal debt, decimal pressure) { lock (_gate) _combat.RecordImpact(id, resources, debt, pressure); }
    public bool CommitImpactBatch(Guid id, IReadOnlyList<CombatantImpactStateMutation> mutations, CombatImpactResolutionResult resolution) { lock (_gate) return _combat.CommitImpactBatch(id, mutations, resolution); }
    public bool CommitImpactBatch(Guid id, IReadOnlyList<CombatantImpactStateMutation> mutations, CombatImpactResolutionResult resolution, string fingerprint) { lock (_gate) return _combat.CommitImpactBatch(id, mutations, resolution, fingerprint); }
    public IReadOnlyList<CombatImpactOutboxEntry> GetPendingImpactOutbox() { lock (_gate) return _combat.GetPendingImpactOutbox(); }
    public bool MarkImpactOutboxDelivered(Guid id) { lock (_gate) return _combat.MarkImpactOutboxDelivered(id); }
    public bool TryCommit(CombatTemporalState expected, CombatTemporalState updated) { lock (_gate) return _combat.TryCommit(expected, updated); }

    public void BeginCombat() { lock (_gate) _player.BeginCombat(); }

    public void CompleteCombat()
    {
        lock (_gate)
        {
            CapturePlayerSurvival();
            _player.CompleteCombat();
            _runtimeCheckpoint = null;
        }
    }

    public void SaveAtRest()
    {
        lock (_gate)
        {
            CapturePlayerSurvival();
            _player.SaveAtRest();
        }
    }

    private void CapturePlayerSurvival()
    {
        foreach (var state in _combat.GetAllCombatants())
        {
            if (_player.Load(state.EntityId) is null)
                continue;

            var previous = _player.LoadCombatSurvivalState(state.EntityId);
            if (previous is not null && previous.Resources == state.Resources)
                continue;

            _player.SaveCombatSurvivalState(new PlayerCombatSurvivalState(
                state.EntityId, state.Resources, previous is null ? 0 : checked(previous.Revision + 1)));
        }
    }

    // Player-domain operations share the runtime gate with lifecycle snapshots and
    // progression commits. This prevents a repository write from interleaving between
    // combat-survival capture and the durable rest/completion transaction.
    public bool TryCreatePlayerAggregate(PlayerCharacter character, SoulWallet soulWallet, PlayerEnergyState energyState)
    {
        ArgumentNullException.ThrowIfNull(character);
        lock (_gate)
        {
            if (_combat.TryGet(character.Id, out _))
                return false;
            return _player.TryCreatePlayerAggregate(character, soulWallet, energyState);
        }
    }

    public void Save(PlayerCharacter character) { lock (_gate) _player.Save(character); }
    public PlayerCharacter? Load(EntityId id) { lock (_gate) return _player.Load(id); }
    public IReadOnlyList<PlayerCharacter> LoadAll() { lock (_gate) return _player.LoadAll(); }
    public bool Delete(EntityId id)
    {
        lock (_gate)
        {
            // A registered combatant is part of the active runtime roster and cannot
            // be removed while its temporal state still exists.
            if (_combat.TryGet(id, out _))
                return false;
            return _player.Delete(id);
        }
    }
    public void SaveWallet(SoulWallet wallet) { lock (_gate) _player.SaveWallet(wallet); }
    public SoulWallet? LoadWallet(EntityId id) { lock (_gate) return _player.LoadWallet(id); }
    public IReadOnlyList<SoulWallet> LoadAllWallets() { lock (_gate) return _player.LoadAllWallets(); }
    public bool DeleteWallet(EntityId id) { lock (_gate) return _player.DeleteWallet(id); }
    public IReadOnlyList<SoulRewardReceipt> LoadAllSoulRewardReceipts()
    { lock (_gate) return _player.LoadAllSoulRewardReceipts(); }
    public bool TryCommitSoulReward(SoulWallet expected, SoulWallet updated, SoulRewardReceipt receipt)
    { lock (_gate) return _player.TryCommitSoulReward(expected, updated, receipt); }
    public void SaveEnergyState(PlayerEnergyState state) { lock (_gate) _player.SaveEnergyState(state); }
    public bool TryUpdateEnergyState(PlayerEnergyState expected, PlayerEnergyState updated)
    { lock (_gate) return _player.TryUpdateEnergyState(expected, updated); }
    public PlayerEnergyState? LoadEnergyState(EntityId id) { lock (_gate) return _player.LoadEnergyState(id); }
    public IReadOnlyList<PlayerEnergyState> LoadAllEnergyStates() { lock (_gate) return _player.LoadAllEnergyStates(); }
    public bool DeleteEnergyState(EntityId id) { lock (_gate) return _player.DeleteEnergyState(id); }
    public void SaveCombatSurvivalState(PlayerCombatSurvivalState state)
    { lock (_gate) _player.SaveCombatSurvivalState(state); }
    public PlayerCombatSurvivalState? LoadCombatSurvivalState(EntityId id)
    { lock (_gate) return _player.LoadCombatSurvivalState(id); }
    public IReadOnlyList<PlayerCombatSurvivalState> LoadAllCombatSurvivalStates()
    { lock (_gate) return _player.LoadAllCombatSurvivalStates(); }
    public bool DeleteCombatSurvivalState(EntityId id)
    { lock (_gate) return _player.DeleteCombatSurvivalState(id); }

    public bool TryCommitPlayerProgression(PlayerCharacter expectedCharacter, PlayerCharacter updatedCharacter,
        SoulWallet expectedWallet, SoulWallet updatedWallet, CombatTemporalState expectedCombatant,
        CombatTemporalState updatedCombatant) =>
        TryCommitPlayerProgression(expectedCharacter, updatedCharacter, expectedWallet, updatedWallet,
            expectedCombatant, updatedCombatant, null, null);

    public bool TryCommitPlayerProgression(PlayerCharacter expectedCharacter, PlayerCharacter updatedCharacter,
        SoulWallet expectedWallet, SoulWallet updatedWallet, CombatTemporalState expectedCombatant,
        CombatTemporalState updatedCombatant, PlayerEnergyState? expectedEnergy, PlayerEnergyState? updatedEnergy)
    {
        ArgumentNullException.ThrowIfNull(expectedCharacter);
        ArgumentNullException.ThrowIfNull(updatedCharacter);
        ArgumentNullException.ThrowIfNull(expectedWallet);
        ArgumentNullException.ThrowIfNull(updatedWallet);
        ArgumentNullException.ThrowIfNull(expectedCombatant);
        ArgumentNullException.ThrowIfNull(updatedCombatant);

        lock (_gate)
        {
            // Preflight the complete temporal snapshot before any durable write. Every
            // temporal mutation exposed by this adapter takes the same gate, so the
            // checked state cannot change between this comparison and TryCommit below.
            if (!_combat.TryGet(expectedCombatant.EntityId, out var current) || current != expectedCombatant)
                return false;
            if (!_player.TryCommitPlayerProgression(expectedCharacter, updatedCharacter, expectedWallet,
                    updatedWallet, expectedCombatant, updatedCombatant, expectedEnergy, updatedEnergy))
                return false;
            if (!_combat.TryCommit(expectedCombatant, updatedCombatant))
                throw new InvalidOperationException("The prevalidated in-memory combat state changed despite the modular runtime gate; durable snapshot was already committed.");
            return true;
        }
    }

    public string? LoadRuntimeCheckpoint() { lock (_gate) return _runtimeCheckpoint; }
    public void SaveRuntimeCheckpoint(string json) { ArgumentNullException.ThrowIfNull(json); lock (_gate) _runtimeCheckpoint = json; }
    public void SaveRuntimeCheckpoint(string json, SimulationInstant completedInstant)
    {
        ArgumentNullException.ThrowIfNull(json);
        lock (_gate)
        {
            _combat.SetCurrentInstant(completedInstant);
            _runtimeCheckpoint = json;
        }
    }

    public void Dispose() => _player.Dispose();
}
