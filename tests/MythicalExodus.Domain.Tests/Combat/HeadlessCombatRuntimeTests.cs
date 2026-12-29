using System.Text.Json;
using MythicalExodus.Application.Combat;
using MythicalExodus.Application.Economy;
using MythicalExodus.Application.Resources;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Progression;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Headless.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class HeadlessCombatRuntimeTests
{
    [Fact]
    public void Modular_runtime_creates_and_reloads_player_aggregate_atomically()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        const string slot = "player-creation";
        try
        {
            using (var runtime = new HeadlessCombatRuntime(
                directory, slot, 60m, new AllowSafePlayerSaveAuthority()))
            {
                var playerId = EntityId.New();
                var created = runtime.CreatePlayerCharacter(playerId, PlayerClass.MagicSwordsman, 275);

                Assert.True(created.IsSuccess);
                Assert.Equal(275L, runtime.SoulWallets.LoadWallet(playerId)!.Balance);
                Assert.Equal(created.Value.EnergyState, runtime.PlayerEnergies.LoadEnergyState(playerId));
                Assert.NotNull(runtime.PlayerCharacters.Load(playerId));
            }

            using var restarted = new HeadlessCombatRuntime(
                directory, slot, 60m, new AllowSafePlayerSaveAuthority());
            var restored = restarted.PlayerCharacters.LoadAll();
            var character = Assert.Single(restored);
            Assert.Equal(PlayerClass.MagicSwordsman, character.Class);
            Assert.Equal(275L, restarted.SoulWallets.LoadWallet(character.Id)!.Balance);
            Assert.Equal(
                new DerivedStatisticsContractFactory().Create(
                    new DerivedStatisticsCalculator().Calculate(character.Attributes)).Resources.MaximumMana.Value,
                restarted.PlayerEnergies.LoadEnergyState(character.Id)!.Mana.Maximum);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Legacy_runtime_rejects_atomic_player_creation()
    {
        var path = CreateTemporaryPath();
        try
        {
            using var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var result = runtime.CreatePlayerCharacter(EntityId.New(), PlayerClass.Warrior, 0);

            Assert.True(result.IsFailure);
            Assert.Equal("character.creation.transaction_unavailable", result.Error!.Code);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Public_player_wallet_and_energy_facades_cannot_be_cast_to_mutable_repositories()
    {
        var path = CreateTemporaryPath();
        try
        {
            using var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);

            Assert.IsAssignableFrom<ISoulWalletReader>(runtime.SoulWallets);
            Assert.IsNotAssignableFrom<ISoulWalletRepository>(runtime.SoulWallets);
            Assert.IsAssignableFrom<IPlayerEnergyStateReader>(runtime.PlayerEnergies);
            Assert.IsNotAssignableFrom<IPlayerEnergyStateRepository>(runtime.PlayerEnergies);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Legacy_json_runtime_does_not_accept_reward_credits_even_with_host_authority()
    {
        var path = CreateTemporaryPath();
        try
        {
            using var runtime = new HeadlessCombatRuntime(
                path, 60m, soulRewardAuthority: new AllowSoulRewardAuthority());
            var result = runtime.CreditSoulReward(new SoulRewardReceipt(
                Guid.NewGuid(), EntityId.New(), SoulRewardSource.Combat, 10));

            Assert.True(result.IsFailure);
            Assert.Equal("souls.reward.authority_unavailable", result.Error!.Code);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Energy_rest_and_specialization_commands_fail_closed_without_host_authority()
    {
        var path = CreateTemporaryPath();
        try
        {
            using var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(
                EntityId.New(), PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);
            var statistics = new DerivedStatisticsContractFactory().Create(
                new DerivedStatisticsCalculator().Calculate(player.Attributes)).Resources;
            var initial = PlayerEnergyState.Create(player.Id, statistics)
                .TrySpend(PlayerEnergyType.Aura, 5m).Value;
            runtime.PlayerEnergyRepository.SaveEnergyState(initial);

            var rest = runtime.RestorePlayerEnergyAtRest(player.Id);
            var unlock = runtime.UnlockPlayerSpecialization(
                player.Id, PlayerEnergyType.NaturalEnergy, 5m);

            Assert.True(rest.IsFailure);
            Assert.Equal("energy.rest.not_authorized", rest.Error!.Code);
            Assert.True(unlock.IsFailure);
            Assert.Equal("energy.unlock.authorization_required", unlock.Error!.Code);
            Assert.Equal(initial, runtime.PlayerEnergies.LoadEnergyState(player.Id));
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Interrupted_combat_reloads_the_last_safe_snapshot()
    {
        var path = CreateTemporaryPath();
        try
        {
            var firstRuntime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var state = CreateState(firstRuntime.Now, postureCurrent: 100m, impactDebt: 0.8m);
            firstRuntime.PlayerCharacters.Save(new PlayerCharacter(
                state.EntityId, PlayerClass.Warrior, PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior)));
            firstRuntime.RegisterCombatant(state, CombatantRole.Player);

            var firstStep = firstRuntime.AdvanceAndProcess(
                SimulationDuration.FromTicks(60),
                Array.Empty<CombatImpactResolutionRequest>());

            Assert.True(firstStep.IsSuccess);
            Assert.Equal(1, firstStep.Value.TemporalProcessing.ProcessedCombatants);
            Assert.Equal(60, firstRuntime.Now.Tick);
            Assert.Equal(78m, Assert.Single(firstRuntime.ActiveCombatants).Resources.Posture.Current);
            Assert.True(firstRuntime.IsCombatInProgress);

            // Dispose simulates process termination: no combat state is committed.
            firstRuntime.Dispose();
            // Simulate process termination without completing the encounter.
            var restartedRuntime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);

            Assert.Equal(0, restartedRuntime.Now.Tick);
            var restoredState = Assert.Single(restartedRuntime.ActiveCombatants);
            Assert.Equal(0, restoredState.LastProcessedAt.Tick);
            Assert.Equal(100m, restoredState.Resources.Posture.Current);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Player_runtime_discards_legacy_enemy_temporal_records_when_opening_a_slot()
    {
        var path = CreateTemporaryPath();
        try
        {
            var playerId = EntityId.New();
            var player = new PlayerCharacter(
                playerId,
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var generatedPlayerState = CreateState(SimulationInstant.Zero, postureCurrent: 100m, impactDebt: 0m);
            var playerState = new CombatTemporalState(
                playerId,
                generatedPlayerState.Resources,
                generatedPlayerState.ResourceStatistics,
                generatedPlayerState.ImpactDebt,
                generatedPlayerState.DebtCapacity,
                generatedPlayerState.DebtDecayTimeSeconds,
                generatedPlayerState.LastProcessedAt,
                generatedPlayerState.PressureReceivedSinceLastUpdate,
                generatedPlayerState.Revision);
            var enemyState = CreateState(SimulationInstant.Zero, postureCurrent: 100m, impactDebt: 0m);

            // Simulate a legacy document containing both player and enemy temporal records.
            using (var legacyStore = new MythicalExodus.Infrastructure.Persistence.JsonCombatTemporalStateStore(path))
            {
                legacyStore.Save(player);
                legacyStore.Register(playerState);
                legacyStore.Register(enemyState);
            }

            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var restored = Assert.Single(runtime.AllCombatants);

            Assert.Equal(playerId, restored.EntityId);
            Assert.Equal(100m, restored.Resources.Posture.Current);
            Assert.Equal(0L, runtime.Now.Tick);
            Assert.DoesNotContain(enemyState.EntityId, runtime.AllCombatants.Select(state => state.EntityId));

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(1, document.RootElement.GetProperty("Combatants").GetArrayLength());
            Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("RuntimeCheckpointJson").ValueKind);
            Assert.Empty(document.RootElement.GetProperty("CommittedImpactIds").EnumerateArray());
            Assert.Empty(document.RootElement.GetProperty("PendingImpactOutbox").EnumerateArray());
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Completed_combat_commits_the_final_snapshot_after_all_actions_resolve()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(
                path, ticksPerSecond: 60m, saveSafetyAuthority: new AllowSafePlayerSaveAuthority());
            var state = CreateState(runtime.Now, postureCurrent: 100m, impactDebt: 0m);
            runtime.PlayerCharacters.Save(new PlayerCharacter(
                state.EntityId, PlayerClass.Warrior, PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior)));
            runtime.RegisterCombatant(state, CombatantRole.Player);

            runtime.BeginCombat();
            var step = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(60),
                Array.Empty<CombatImpactResolutionRequest>());

            Assert.True(step.IsSuccess);
            Assert.True(runtime.IsCombatInProgress);
            Assert.Equal(60L, runtime.Now.Tick);

            runtime.CompleteCombat();

            Assert.False(runtime.IsCombatInProgress);
            runtime.Dispose();
            var restored = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            Assert.Equal(60L, restored.Now.Tick);
            Assert.Equal(60L, Assert.Single(restored.AllCombatants).LastProcessedAt.Tick);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Combat_completion_is_rejected_without_authoritative_host_safety_confirmation()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            runtime.BeginCombat();

            var exception = Assert.Throws<InvalidOperationException>(() => runtime.CompleteCombat());

            Assert.Contains("authoritative", exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(runtime.IsCombatInProgress);
            runtime.Dispose();
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Rest_save_is_rejected_without_authoritative_world_safety_confirmation()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);

            var exception = Assert.Throws<InvalidOperationException>(() => runtime.SaveAtRest());

            Assert.Contains("authoritative", exception.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(runtime.IsCombatInProgress);
            runtime.Dispose();
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Combat_completion_preserves_the_encounter_when_host_authority_denies_it()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(
                path,
                ticksPerSecond: 60m,
                saveSafetyAuthority: new DenyCombatCompletionAuthority());
            runtime.BeginCombat();

            var exception = Assert.Throws<InvalidOperationException>(() => runtime.CompleteCombat());

            Assert.Equal("The encounter is still resolving.", exception.Message);
            Assert.True(runtime.IsCombatInProgress);
            runtime.Dispose();
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Player_character_repository_mutations_during_combat_are_not_durable_after_interruption()
    {
        var path = CreateTemporaryPath();
        try
        {
            var setup = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            setup.PlayerCharacters.Save(player);
            var originalVitality = player.Attributes.Vitality;
            setup.Dispose();

            var encounter = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            encounter.BeginCombat();

            Assert.True(player.TryIncreaseAttribute(CharacterAttribute.Vitality).IsSuccess);
            encounter.PlayerCharacters.Save(player);
            Assert.Equal(originalVitality + 1, encounter.PlayerCharacters.Load(player.Id)!.Attributes.Vitality);

            // The in-memory repository reflects the encounter mutation, but an interrupted
            // encounter must leave the previously committed player snapshot untouched.
            encounter.Dispose();
            var restarted = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var restoredPlayer = restarted.PlayerCharacters.Load(player.Id);

            Assert.NotNull(restoredPlayer);
            Assert.Equal(originalVitality, restoredPlayer!.Attributes.Vitality);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Wallet_and_energy_mutations_during_combat_are_not_durable_after_interruption()
    {
        var path = CreateTemporaryPath();
        try
        {
            var playerId = EntityId.New();
            var attributes = PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior);
            var resourceStatistics = new DerivedStatisticsContractFactory()
                .Create(new DerivedStatisticsCalculator().Calculate(attributes)).Resources;
            var initialWallet = SoulWallet.Create(playerId, 1_000);
            var initialEnergy = PlayerEnergyState.Create(playerId, resourceStatistics);

            var setup = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            setup.SoulWalletRepository.SaveWallet(initialWallet);
            setup.PlayerEnergyRepository.SaveEnergyState(initialEnergy);
            setup.Dispose();

            var encounter = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            encounter.BeginCombat();

            var creditedWallet = initialWallet.TryCredit(250).Value;
            encounter.SoulWalletRepository.SaveWallet(creditedWallet);
            var spentEnergy = encounter.SpendPlayerEnergy(playerId, PlayerEnergyType.Aura, 10m);

            Assert.True(spentEnergy.IsSuccess);
            Assert.Equal(1_250L, encounter.SoulWallets.LoadWallet(playerId)!.Balance);
            Assert.Equal(initialEnergy.Aura.Current - 10m,
                encounter.PlayerEnergies.LoadEnergyState(playerId)!.Aura.Current);

            // Both repositories may reflect in-memory encounter changes, but neither
            // mutation may replace the last durable player snapshot before combat ends.
            encounter.Dispose();
            var restarted = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);

            Assert.Equal(1_000L, restarted.SoulWallets.LoadWallet(playerId)!.Balance);
            Assert.Equal(initialEnergy.Aura.Current,
                restarted.PlayerEnergies.LoadEnergyState(playerId)!.Aura.Current);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Interrupted_combat_does_not_restore_pending_tick_or_action_state()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = CreateRuntimeWithTwoPlayers(path, out var attacker, out var defender);
            runtime.Actions.TryScheduleImmediately(
                attacker.Id, CombatScheduledActionKind.Offensive,
                CreateActionTimeline("journal.attack"));
            var firstRequest = CreatePlayerImpactRequest(runtime, attacker.Id, defender.Id);

            var interrupted = runtime.AdvanceAndProcessScheduled(
                SimulationDuration.FromTicks(1),
                [new ScheduledCombatImpactRequest(long.MaxValue, firstRequest)]);
            Assert.True(interrupted.IsFailure);
            Assert.Equal(1L, runtime.Now.Tick);
            Assert.True(runtime.IsCombatInProgress);

            runtime.Dispose();
            // Restart loads only the pre-encounter safe save; the pending journal and
            // combat actions are not a player continuation path.
            var restored = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            restored.AttachRestoredCombatant(CombatantDefinition.ForPlayer(attacker, 100m, 2m));
            restored.AttachRestoredCombatant(CombatantDefinition.ForPlayer(defender, 100m, 2m));

            Assert.Equal(0L, restored.Now.Tick);
            Assert.Empty(restored.Actions.GetActiveActions(attacker.Id));
            Assert.False(restored.IsCombatInProgress);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Migrates_legacy_pending_actions_into_an_external_policy_and_persists_the_migration()
    {
        var path = CreateTemporaryPath();
        try
        {
            var setup = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(
                EntityId.New(), PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            setup.PlayerCharacters.Save(player);
            setup.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            // Simulate a legacy file containing an active combat checkpoint.
            new MythicalExodus.Infrastructure.Persistence.JsonCombatTemporalStateStore(path)
                .SaveRuntimeCheckpoint("""{"Scheduler":{"ActiveActions":[{"ActionId":"legacy.active"}]}}""");

            var restarted = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);

            Assert.Equal(0L, restarted.Now.Tick);
            Assert.Empty(restarted.Actions.GetAllActiveActions());
            Assert.False(restarted.IsCombatInProgress);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Interrupted_combat_does_not_restore_player_admission_intents()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(
                EntityId.New(), PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            runtime.Actions.TryScheduleImmediately(
                player.Id,
                CombatScheduledActionKind.Ability,
                CreateActionTimeline("player.persisted-commitment"));
            var pendingTimeline = CreateActionTimeline("player.persisted-pending-attack");
            var pending = runtime.PlayerActions.Submit(
                new CombatActionRequest(pendingTimeline.ActionId, player.Id),
                CombatScheduledActionKind.Offensive,
                pendingTimeline);
            Assert.Equal(CombatActionScheduleStatus.Deferred, pending.Status);

            var firstStep = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(2),
                Array.Empty<CombatImpactResolutionRequest>());
            Assert.True(firstStep.IsSuccess);
            Assert.True(runtime.IsCombatInProgress);

            using (var document = JsonDocument.Parse(File.ReadAllText(path)))
            {
                Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("RuntimeCheckpointJson").ValueKind);
            }

            runtime.Dispose();
            var restored = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            Assert.Equal(0L, restored.Now.Tick);
            restored.AttachRestoredCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));
            Assert.Empty(restored.Actions.GetAllActiveActions());
            Assert.False(restored.IsCombatInProgress);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Headless_runtime_advances_actions_for_two_real_player_characters_on_one_clock()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var firstPlayer = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var secondPlayer = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));

            runtime.PlayerCharacters.Save(firstPlayer);
            runtime.PlayerCharacters.Save(secondPlayer);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(firstPlayer, 100m, 2m));
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(secondPlayer, 100m, 2m));

            var firstAction = runtime.Actions.TryScheduleImmediately(
                firstPlayer.Id,
                CombatScheduledActionKind.Offensive,
                CreateActionTimeline("player-one.attack"));
            var secondAction = runtime.Actions.TryScheduleImmediately(
                secondPlayer.Id,
                CombatScheduledActionKind.Offensive,
                CreateActionTimeline("player-two.attack"));

            var step = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(3),
                Array.Empty<CombatImpactResolutionRequest>());

            Assert.True(step.IsSuccess);
            Assert.Equal(3L, runtime.Now.Tick);
            Assert.Equal(runtime.Now.Tick, runtime.Actions.CurrentTick);
            Assert.Equal(CombatActionScheduleStatus.Started, firstAction.Status);
            Assert.Equal(CombatActionScheduleStatus.Started, secondAction.Status);

            var firstScheduled = Assert.Single(runtime.Actions.GetActiveActions(firstPlayer.Id));
            var secondScheduled = Assert.Single(runtime.Actions.GetActiveActions(secondPlayer.Id));
            Assert.Equal(firstPlayer.Id, firstScheduled.CombatantId);
            Assert.Equal(secondPlayer.Id, secondScheduled.CombatantId);
            Assert.Equal(3L, firstScheduled.Execution.CurrentTick);
            Assert.Equal(3L, secondScheduled.Execution.CurrentTick);

            runtime.SetCombatantActive(firstPlayer.Id, isActive: false);
            Assert.Empty(runtime.Actions.GetActiveActions(firstPlayer.Id));
            var inactiveRequest = runtime.Actions.TryScheduleImmediately(
                firstPlayer.Id,
                CombatScheduledActionKind.Block,
                CreateActionTimeline("player-one.block"));
            Assert.Equal(CombatActionScheduleStatus.Rejected, inactiveRequest.Status);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Scheduled_impact_is_rejected_before_the_authored_hitbox_window()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = CreateRuntimeWithTwoPlayers(path, out var attacker, out var defender);
            var action = runtime.Actions.TryScheduleImmediately(
                attacker.Id,
                CombatScheduledActionKind.Offensive,
                CreateActionTimeline("attacker.attack", openTick: 2, closeTick: 3));
            var impact = CreatePlayerImpactRequest(runtime, attacker.Id, defender.Id);

            var result = runtime.AdvanceAndProcessScheduled(
                SimulationDuration.FromTicks(1),
                [new ScheduledCombatImpactRequest(action.ActionInstanceId, impact)]);

            Assert.True(result.IsFailure);
            Assert.Equal("combat.runtime.impact_outside_active_window", result.Error!.Code);
            Assert.Empty(runtime.PublishedImpacts);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Scheduled_impact_resolves_inside_the_authored_hitbox_window()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = CreateRuntimeWithTwoPlayers(path, out var attacker, out var defender);
            var action = runtime.Actions.TryScheduleImmediately(
                attacker.Id,
                CombatScheduledActionKind.Offensive,
                CreateActionTimeline("attacker.attack", openTick: 2, closeTick: 3));
            var impact = CreatePlayerImpactRequest(runtime, attacker.Id, defender.Id);

            var result = runtime.AdvanceAndProcessScheduled(
                SimulationDuration.FromTicks(2),
                [new ScheduledCombatImpactRequest(action.ActionInstanceId, impact)]);

            Assert.True(result.IsSuccess);
            Assert.Single(result.Value.ImpactBatch);
            Assert.Single(runtime.PublishedImpacts);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Scheduled_impact_cannot_use_an_action_owned_by_another_combatant()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = CreateRuntimeWithTwoPlayers(path, out var attacker, out var defender);
            var otherAction = runtime.Actions.TryScheduleImmediately(
                defender.Id,
                CombatScheduledActionKind.Offensive,
                CreateActionTimeline("defender.attack", openTick: 1, closeTick: 8));
            var impact = CreatePlayerImpactRequest(runtime, attacker.Id, defender.Id);

            var result = runtime.AdvanceAndProcessScheduled(
                SimulationDuration.FromTicks(2),
                [new ScheduledCombatImpactRequest(otherAction.ActionInstanceId, impact)]);

            Assert.True(result.IsFailure);
            Assert.Equal("combat.runtime.scheduled_action_not_active", result.Error!.Code);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Inactive_combatants_return_to_the_last_safe_snapshot_after_interruption()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var state = CreateState(runtime.Now, postureCurrent: 100m, impactDebt: 0m);
            runtime.PlayerCharacters.Save(new PlayerCharacter(
                state.EntityId, PlayerClass.Warrior, PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior)));
            runtime.RegisterCombatant(state, CombatantRole.Player);
            runtime.SetCombatantActive(state.EntityId, isActive: false);

            var step = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(60),
                Array.Empty<CombatImpactResolutionRequest>());

            Assert.True(step.IsSuccess);
            Assert.Equal(0, step.Value.TemporalProcessing.ProcessedCombatants);
            Assert.Empty(runtime.ActiveCombatants);
            Assert.Equal(SimulationInstant.Zero, Assert.Single(runtime.AllCombatants).LastProcessedAt);
            Assert.True(runtime.IsCombatInProgress);

            runtime.Dispose();
            var restarted = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            Assert.Equal(0, restarted.Now.Tick);
            Assert.Empty(restarted.ActiveCombatants);
            Assert.Single(restarted.AllCombatants);

            restarted.SetCombatantActive(state.EntityId, isActive: true);
            Assert.Equal(0, Assert.Single(restarted.ActiveCombatants).LastProcessedAt.Tick);

            var resumedStep = restarted.AdvanceAndProcess(
                SimulationDuration.FromTicks(60),
                Array.Empty<CombatImpactResolutionRequest>());

            Assert.True(resumedStep.IsSuccess);
            Assert.Equal(1, resumedStep.Value.TemporalProcessing.ProcessedCombatants);
            Assert.Equal(60, restarted.Now.Tick);
            Assert.Equal(60, Assert.Single(restarted.ActiveCombatants).LastProcessedAt.Tick);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Sequential_impacts_refresh_shared_participant_state_and_revision_within_one_step()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var playerState = CreateState(runtime.Now, postureCurrent: 0m, impactDebt: 0m);
            var enemyState = CreateState(runtime.Now, postureCurrent: 0m, impactDebt: 0m);
            runtime.RegisterCombatant(playerState);
            runtime.RegisterCombatant(enemyState);

            // Both requests intentionally carry the same initial snapshots.
            // The runtime must rebase the second one after the first impact commits.
            var player = CreateContext(playerState, CombatantRole.Player);
            var enemy = CreateContext(enemyState, CombatantRole.Enemy);
            var firstImpact = CreateImpactRequest(player, enemy);
            var secondImpact = CreateImpactRequest(player, enemy);

            var step = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(60),
                [firstImpact, secondImpact]);

            Assert.True(step.IsSuccess);
            Assert.Equal(2, step.Value.ImpactBatch.Count);
            Assert.Equal(2, runtime.PublishedImpacts.Count);
            var updatedEnemy = Assert.Single(runtime.AllCombatants, state => state.EntityId == enemyState.EntityId);
            Assert.Equal(3, updatedEnemy.Revision);
            Assert.True(updatedEnemy.Resources.Vitality.Bars[0].Current < enemyState.Resources.Vitality.Bars[0].Current);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Rejects_non_positive_step_duration_without_advancing_the_clock()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);

            var result = runtime.AdvanceAndProcess(
                SimulationDuration.Zero,
                Array.Empty<CombatImpactResolutionRequest>());

            Assert.True(result.IsFailure);
            Assert.Equal("combat.runtime.invalid_step_duration", result.Error!.Code);
            Assert.Equal(0, runtime.Now.Tick);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Rejects_a_different_tick_rate_when_reopening_an_existing_save()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(60),
                Array.Empty<CombatImpactResolutionRequest>());

            var exception = Assert.Throws<InvalidOperationException>(
                () => new HeadlessCombatRuntime(path, ticksPerSecond: 30m));

            Assert.Contains("60", exception.Message);
            Assert.Contains("30", exception.Message);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Player_character_and_combat_state_share_one_versioned_atomic_save_document()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            Assert.True(player.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);

            runtime.PlayerCharacters.Save(player);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));
            var before = runtime.CreateImpactContext(player.Id).Value;

            var restarted = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var restoredPlayer = restarted.PlayerCharacters.Load(player.Id);
            Assert.NotNull(restoredPlayer);
            Assert.Equal(player.Attributes, restoredPlayer.Attributes);
            Assert.Equal(player.InitialAttributes, restoredPlayer.InitialAttributes);
            Assert.Equal(player.Level, restoredPlayer.Level);

            restarted.AttachRestoredCombatant(CombatantDefinition.ForPlayer(restoredPlayer, 100m, 2m));
            var after = restarted.CreateImpactContext(player.Id).Value;

            Assert.Equal(before.StateRevision, after.StateRevision);
            Assert.Equal(before.Resources.Vitality.CurrentBar!.Current,
                after.Resources.Vitality.CurrentBar!.Current);
            Assert.Equal(before.Resources.Posture.Current, after.Resources.Posture.Current);

            var document = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(9, document.RootElement.GetProperty("SchemaVersion").GetInt32());
            Assert.Equal(0, document.RootElement.GetProperty("SoulWallets").GetArrayLength());
            Assert.Equal(0, document.RootElement.GetProperty("PlayerEnergyStates").GetArrayLength());
            Assert.Equal(1, document.RootElement.GetProperty("PlayerCharacters").GetArrayLength());
            Assert.Equal(1, document.RootElement.GetProperty("Combatants").GetArrayLength());
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Player_character_repository_returns_detached_snapshots()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);

            var loaded = runtime.PlayerCharacters.Load(player.Id)!;
            Assert.True(loaded.TryIncreaseAttribute(CharacterAttribute.Vitality).IsSuccess);

            var reloaded = runtime.PlayerCharacters.Load(player.Id)!;
            Assert.Equal(player.Attributes, reloaded.Attributes);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Player_progression_wallet_and_combat_resource_transition_commit_as_one_save_transaction()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);
            runtime.SoulWalletRepository.SaveWallet(SoulWallet.Create(player.Id, 1_000));
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            var expectedPlayer = runtime.PlayerCharacters.Load(player.Id)!;
            var expectedWallet = runtime.SoulWallets.LoadWallet(player.Id)!;
            var soulCost = runtime.ProgressionCosts.GetCostForTargetLevel(expectedPlayer.Level + 1);
            var expectedCombatant = Assert.Single(runtime.AllCombatants);
            var updatedPlayer = PlayerCharacter.Restore(
                expectedPlayer.Id,
                expectedPlayer.Class,
                expectedPlayer.InitialAttributes,
                expectedPlayer.Attributes,
                expectedPlayer.IsActive);
            Assert.True(updatedPlayer.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);

            var updatedDefinition = CombatantDefinition.ForPlayer(updatedPlayer, 100m, 2m);
            var contracts = new DerivedStatisticsContractFactory().Create(
                new DerivedStatisticsCalculator().Calculate(updatedPlayer.Attributes));
            var profile = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
            var updatedResources = new CombatantResourceState(
                new VitalityTrack(new[]
                {
                    new ResourcePool(
                        profile.Vitality.CurrentBar!.Id,
                        expectedCombatant.Resources.Vitality.CurrentBar!.Current,
                        profile.Vitality.CurrentBar.Maximum)
                }),
                new ResourcePool(
                    profile.Posture.Id,
                    expectedCombatant.Resources.Posture.Current,
                    profile.Posture.Maximum));

            var result = runtime.PurchaseAttributePoint(
                expectedPlayer,
                updatedPlayer,
                expectedWallet,
                updatedDefinition,
                updatedResources);

            Assert.True(result.IsSuccess);
            Assert.Equal(expectedCombatant.Revision + 1, result.Value);
            var context = runtime.CreateImpactContext(player.Id).Value;
            Assert.Equal(updatedPlayer.Attributes, context.Attributes);
            Assert.Equal(expectedCombatant.Resources.Vitality.CurrentBar!.Current,
                context.Resources.Vitality.CurrentBar!.Current);
            Assert.True(context.Resources.Vitality.CurrentBar.Maximum >
                expectedCombatant.Resources.Vitality.CurrentBar.Maximum);
            Assert.Equal(updatedPlayer.Attributes, runtime.PlayerCharacters.Load(player.Id)!.Attributes);
            Assert.Equal(expectedWallet.Balance - soulCost, runtime.SoulWallets.LoadWallet(player.Id)!.Balance);
            Assert.Equal(expectedWallet.Revision + 1, runtime.SoulWallets.LoadWallet(player.Id)!.Revision);

            // Reusing any stale participant snapshot must fail without a partial commit.
            var staleRetry = runtime.PurchaseAttributePoint(
                expectedPlayer,
                updatedPlayer,
                expectedWallet,
                updatedDefinition,
                updatedResources);
            Assert.True(staleRetry.IsFailure);
            Assert.Equal("character.progression.revision_conflict", staleRetry.Error!.Code);
            Assert.Equal(result.Value, runtime.CreateImpactContext(player.Id).Value.StateRevision);

            var restarted = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var restoredPlayer = restarted.PlayerCharacters.Load(player.Id)!;
            restarted.AttachRestoredCombatant(CombatantDefinition.ForPlayer(restoredPlayer, 100m, 2m));
            Assert.Equal(updatedPlayer.Attributes, restarted.CreateImpactContext(player.Id).Value.Attributes);
            Assert.Equal(result.Value, restarted.CreateImpactContext(player.Id).Value.StateRevision);
            Assert.Equal(expectedWallet.Balance - soulCost, restarted.SoulWallets.LoadWallet(player.Id)!.Balance);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void AttributePurchase_CommitsPlayerWalletCombatAndEnergyAsOneAtomicSnapshot()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(EntityId.New(), PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);
            runtime.SoulWalletRepository.SaveWallet(SoulWallet.Create(player.Id, 5_000));
            var initialContracts = new DerivedStatisticsContractFactory().Create(
                new DerivedStatisticsCalculator().Calculate(player.Attributes));
            var initialEnergy = PlayerEnergyState.Create(player.Id, initialContracts.Resources)
                .TrySpend(PlayerEnergyType.Aura, 1m).Value;
            runtime.PlayerEnergyRepository.SaveEnergyState(initialEnergy);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            var expectedPlayer = runtime.PlayerCharacters.Load(player.Id)!;
            var expectedWallet = runtime.SoulWallets.LoadWallet(player.Id)!;
            var expectedEnergy = runtime.PlayerEnergies.LoadEnergyState(player.Id)!;
            var beforeCombat = runtime.CreateImpactContext(player.Id).Value;
            var updatedPlayer = PlayerCharacter.Restore(expectedPlayer.Id, expectedPlayer.Class,
                expectedPlayer.InitialAttributes, expectedPlayer.Attributes, expectedPlayer.IsActive);
            Assert.True(updatedPlayer.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);
            var updatedDefinition = CombatantDefinition.ForPlayer(updatedPlayer, 100m, 2m);
            var updatedContracts = new DerivedStatisticsContractFactory().Create(
                new DerivedStatisticsCalculator().Calculate(updatedPlayer.Attributes));
            var profile = new CombatantResourceFactory().Create(player.Id, updatedContracts.Resources);
            var updatedResources = new CombatantResourceState(
                new VitalityTrack(new[]
                {
                    new ResourcePool(profile.Vitality.CurrentBar!.Id,
                        beforeCombat.Resources.Vitality.CurrentBar!.Current, profile.Vitality.CurrentBar.Maximum)
                }),
                new ResourcePool(profile.Posture.Id,
                    beforeCombat.Resources.Posture.Current, profile.Posture.Maximum));
            var currents = new Dictionary<PlayerEnergyType, decimal>
            {
                [PlayerEnergyType.Aura] = expectedEnergy.Aura.Current,
                [PlayerEnergyType.Mana] = expectedEnergy.Mana.Current,
                [PlayerEnergyType.Prana] = expectedEnergy.Prana.Current,
                [PlayerEnergyType.NaturalEnergy] = expectedEnergy.NaturalEnergy.Current,
                [PlayerEnergyType.AstralPower] = expectedEnergy.AstralPower.Current,
                [PlayerEnergyType.AbyssalEnergy] = expectedEnergy.AbyssalEnergy.Current
            };
            var updatedEnergy = expectedEnergy.TryReconfigure(updatedContracts.Resources, currents).Value;

            var omittedEnergy = runtime.PurchaseAttributePoint(
                expectedPlayer, updatedPlayer, expectedWallet, updatedDefinition, updatedResources);
            Assert.True(omittedEnergy.IsFailure);
            Assert.Equal("character.progression.energy_state_required", omittedEnergy.Error!.Code);
            Assert.Equal(expectedEnergy, runtime.PlayerEnergies.LoadEnergyState(player.Id));

            var result = runtime.PurchaseAttributePoint(
                expectedPlayer, updatedPlayer, expectedWallet, updatedDefinition,
                updatedResources, expectedEnergy, updatedEnergy);

            Assert.True(result.IsSuccess);
            Assert.Equal(updatedPlayer.Attributes, runtime.PlayerCharacters.Load(player.Id)!.Attributes);
            Assert.Equal(expectedWallet.Balance - runtime.ProgressionCosts.GetCostForTargetLevel(updatedPlayer.Level),
                runtime.SoulWallets.LoadWallet(player.Id)!.Balance);
            Assert.Equal(updatedEnergy, runtime.PlayerEnergies.LoadEnergyState(player.Id));
            Assert.Equal(expectedEnergy.Revision + 1, runtime.PlayerEnergies.LoadEnergyState(player.Id)!.Revision);

            var restarted = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            Assert.Equal(updatedEnergy, restarted.PlayerEnergies.LoadEnergyState(player.Id));
            Assert.Equal(updatedPlayer.Attributes, restarted.PlayerCharacters.Load(player.Id)!.Attributes);

            var stale = runtime.PurchaseAttributePoint(
                expectedPlayer, updatedPlayer, expectedWallet, updatedDefinition,
                updatedResources, expectedEnergy, updatedEnergy);
            Assert.True(stale.IsFailure);
            Assert.Equal("character.progression.revision_conflict", stale.Error!.Code);
            Assert.Equal(updatedEnergy, runtime.PlayerEnergies.LoadEnergyState(player.Id));
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void AttributePurchase_WithStaleWalletDoesNotCommitPlayerOrCombatChanges()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(EntityId.New(), PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);
            runtime.SoulWalletRepository.SaveWallet(SoulWallet.Create(player.Id, 5_000));
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            var expectedPlayer = runtime.PlayerCharacters.Load(player.Id)!;
            var expectedWallet = runtime.SoulWallets.LoadWallet(player.Id)!;
            var before = runtime.CreateImpactContext(player.Id).Value;
            runtime.SoulWalletRepository.SaveWallet(expectedWallet.TryCredit(25).Value);

            var updatedPlayer = PlayerCharacter.Restore(expectedPlayer.Id, expectedPlayer.Class,
                expectedPlayer.InitialAttributes, expectedPlayer.Attributes, expectedPlayer.IsActive);
            Assert.True(updatedPlayer.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);
            var definition = CombatantDefinition.ForPlayer(updatedPlayer, 100m, 2m);
            var contracts = new DerivedStatisticsContractFactory().Create(
                new DerivedStatisticsCalculator().Calculate(updatedPlayer.Attributes));
            var profile = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
            var resources = new CombatantResourceState(
                new VitalityTrack(new[]
                {
                    new ResourcePool(profile.Vitality.CurrentBar!.Id,
                        before.Resources.Vitality.CurrentBar!.Current, profile.Vitality.CurrentBar.Maximum)
                }),
                new ResourcePool(profile.Posture.Id, before.Resources.Posture.Current, profile.Posture.Maximum));

            var result = runtime.PurchaseAttributePoint(expectedPlayer, updatedPlayer, expectedWallet, definition, resources);

            Assert.True(result.IsFailure);
            Assert.Equal("character.progression.revision_conflict", result.Error!.Code);
            Assert.Equal(expectedPlayer.Attributes, runtime.PlayerCharacters.Load(player.Id)!.Attributes);
            Assert.Equal(5_025L, runtime.SoulWallets.LoadWallet(player.Id)!.Balance);
            Assert.Equal(before.StateRevision, runtime.CreateImpactContext(player.Id).Value.StateRevision);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void AttributePurchase_WithInsufficientSoulsLeavesAllThreeDomainsUnchanged()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);
            runtime.SoulWalletRepository.SaveWallet(SoulWallet.Create(player.Id, 5));
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            var expectedPlayer = runtime.PlayerCharacters.Load(player.Id)!;
            var expectedWallet = runtime.SoulWallets.LoadWallet(player.Id)!;
            var before = runtime.CreateImpactContext(player.Id).Value;
            var updatedPlayer = PlayerCharacter.Restore(
                expectedPlayer.Id,
                expectedPlayer.Class,
                expectedPlayer.InitialAttributes,
                expectedPlayer.Attributes,
                expectedPlayer.IsActive);
            Assert.True(updatedPlayer.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);
            var updatedDefinition = CombatantDefinition.ForPlayer(updatedPlayer, 100m, 2m);

            var result = runtime.PurchaseAttributePoint(
                expectedPlayer,
                updatedPlayer,
                expectedWallet,
                updatedDefinition,
                before.Resources);

            Assert.True(result.IsFailure);
            Assert.Equal("souls.insufficient_balance", result.Error!.Code);
            Assert.Equal(expectedPlayer.Attributes, runtime.PlayerCharacters.Load(player.Id)!.Attributes);
            Assert.Equal(5L, runtime.SoulWallets.LoadWallet(player.Id)!.Balance);
            Assert.Equal(before.StateRevision, runtime.CreateImpactContext(player.Id).Value.StateRevision);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void CombatantDefinitionRetainsModifierDescriptionsWithoutApplyingUnapprovedRules()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var attributes = new CharacterAttributes(10, 11, 12, 13, 14, 15, 16, 17);
            var modifier = new StatModifier(
                EntityId.New(),
                EntityId.New(),
                new StatId("MaximumVitality"),
                StatModifierOperation.Flat,
                75m);
            var modifiers = new StatModifierSet([modifier]);
            var definition = new CombatantDefinition(
                EntityId.New(),
                CombatantRole.Enemy,
                attributes,
                100m,
                2m,
                modifiers: modifiers);
            var baseSnapshot = new DerivedStatisticsCalculator().Calculate(attributes);

            runtime.RegisterCombatant(definition);

            var state = Assert.Single(runtime.AllCombatants);
            Assert.Same(modifiers, definition.Modifiers);
            Assert.Single(definition.Modifiers.Modifiers);
            Assert.Equal(baseSnapshot.Get(DerivedStatisticId.MaximumVitality),
                state.ResourceStatistics.MaximumVitality.Value);
            Assert.Equal(attributes, definition.Attributes);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Scheduled_impact_uses_active_held_block_intent_from_the_defender()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = CreateRuntimeWithTwoPlayers(path, out var attacker, out var defender);
            var blockTimeline = new CombatActionTimelineDefinition(
                new ActionId("defender.block"),
                durationTicks: 10,
                recoveryTicks: 0,
                activeWindows: [],
                activePhaseStartsAtTick: 1);
            var block = runtime.PlayerActions.SubmitBlockInput(
                defender.Id,
                new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
                perfectWindow: null,
                blockTimeline: blockTimeline);
            var attack = runtime.Actions.TryScheduleImmediately(
                attacker.Id,
                CombatScheduledActionKind.Offensive,
                CreateActionTimeline("attacker.attack", openTick: 2, closeTick: 3));

            var firstStep = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(1),
                Array.Empty<CombatImpactResolutionRequest>());
            Assert.True(firstStep.IsSuccess);

            var heldBlock = runtime.PlayerActions.SubmitBlockInput(
                defender.Id,
                new CombatBlockInputFrame(PressedThisTick: false, IsHeld: true),
                perfectWindow: null,
                blockTimeline: blockTimeline);

            var result = runtime.AdvanceAndProcessScheduled(
                SimulationDuration.FromTicks(1),
                [new ScheduledCombatImpactRequest(
                    attack.ActionInstanceId,
                    CreatePlayerImpactRequest(runtime, attacker.Id, defender.Id),
                    heldBlock.Intent)]);

            Assert.True(result.IsSuccess);
            var impact = Assert.Single(result.Value.ImpactBatch);
            Assert.Equal(0m, impact.DefenderImpact.VitalityDamageApplied);
            Assert.NotNull(impact.Resonance);
            Assert.True(impact.DefenderBlockedPosturePressure > 0m);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Releasing_block_before_impact_prevents_normal_block_even_while_action_timeline_is_active()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = CreateRuntimeWithTwoPlayers(path, out var attacker, out var defender);
            var blockTimeline = new CombatActionTimelineDefinition(
                new ActionId("defender.block"),
                durationTicks: 10,
                recoveryTicks: 0,
                activeWindows: [],
                activePhaseStartsAtTick: 1);
            runtime.PlayerActions.SubmitBlockInput(
                defender.Id,
                new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
                perfectWindow: null,
                blockTimeline: blockTimeline);
            var attack = runtime.Actions.TryScheduleImmediately(
                attacker.Id,
                CombatScheduledActionKind.Offensive,
                CreateActionTimeline("attacker.attack", openTick: 2, closeTick: 3));

            var firstStep = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(1),
                Array.Empty<CombatImpactResolutionRequest>());
            Assert.True(firstStep.IsSuccess);

            var released = runtime.PlayerActions.SubmitBlockInput(
                defender.Id,
                new CombatBlockInputFrame(PressedThisTick: false, IsHeld: false),
                perfectWindow: null,
                blockTimeline: blockTimeline);

            var result = runtime.AdvanceAndProcessScheduled(
                SimulationDuration.FromTicks(1),
                [new ScheduledCombatImpactRequest(
                    attack.ActionInstanceId,
                    CreatePlayerImpactRequest(runtime, attacker.Id, defender.Id),
                    released.Intent)]);

            Assert.True(result.IsSuccess);
            Assert.True(Assert.Single(result.Value.ImpactBatch).DefenderImpact.VitalityDamageApplied > 0m);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Scheduled_impact_uses_perfect_block_activation_edge_from_the_same_tick_window()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var attacker = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(attacker);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(attacker, 100m, 2m));

            var defenderId = EntityId.New();
            runtime.RegisterCombatant(new CombatantDefinition(
                defenderId,
                CombatantRole.Enemy,
                new CharacterAttributes(5, 5, 5, 5, 5, 5, 5, 5),
                100m,
                2m));

            var attack = runtime.Actions.TryScheduleImmediately(
                attacker.Id,
                CombatScheduledActionKind.Offensive,
                CreateActionTimeline("attacker.attack", openTick: 2, closeTick: 3));
            var advance = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(2),
                Array.Empty<CombatImpactResolutionRequest>());
            Assert.True(advance.IsSuccess);

            var blockTimeline = new CombatActionTimelineDefinition(
                new ActionId("enemy.perfect-block"),
                durationTicks: 10,
                recoveryTicks: 0,
                activeWindows: [],
                activePhaseStartsAtTick: 1);
            var block = runtime.ActionInputs.SubmitBlockInput(
                defenderId,
                new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
                new CombatPerfectBlockWindow(runtime.Now.Tick, runtime.Now.Tick),
                blockTimeline);

            Assert.True(block.Intent.WasActivatedInsidePerfectWindow);
            var result = runtime.AdvanceAndProcessScheduled(
                SimulationDuration.FromTicks(1),
                [new ScheduledCombatImpactRequest(
                    attack.ActionInstanceId,
                    CreatePlayerImpactRequest(runtime, attacker.Id, defenderId),
                    block.Intent)]);

            Assert.True(result.IsSuccess);
            var impact = Assert.Single(result.Value.ImpactBatch);
            Assert.Equal(0m, impact.DefenderImpact.VitalityDamageApplied);
            Assert.NotNull(impact.Resonance);
            Assert.True(impact.Resonance!.DiscardedPressure > 0m);
            Assert.Equal(0m, impact.AttackerBlockedPosturePressure);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Two_player_exchange_resolves_a_geometric_held_block_then_a_scheduled_counterattack()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var firstPlayer = new PlayerCharacter(
                EntityId.New(), PlayerClass.Warrior, PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var secondPlayer = new PlayerCharacter(
                EntityId.New(), PlayerClass.Warrior, PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(firstPlayer);
            runtime.PlayerCharacters.Save(secondPlayer);

            var bodyMap = new CombatBodyCollisionMap([
                new CombatBodyCollisionZone("torso", new CombatLocalSphere(CombatVector3.Zero, 0.1m))
            ]);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(
                firstPlayer, 100m, 2m, bodyCollisionMap: bodyMap));
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(
                secondPlayer, 100m, 2m, bodyCollisionMap: bodyMap));
            runtime.Spatial.SetState(new CombatantSpatialState(
                firstPlayer.Id, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
            runtime.Spatial.SetState(new CombatantSpatialState(
                secondPlayer.Id, new CombatVector3(0m, 0m, 0.5m), CombatFacing.Forward, CombatVector3.Zero));

            var initialFirst = runtime.CreateImpactContext(firstPlayer.Id).Value;
            var initialSecond = runtime.CreateImpactContext(secondPlayer.Id).Value;
            var weapon = new CombatWeaponCollisionProfile([
                new CombatWeaponCollisionPart("blade",
                    new CombatLocalSphere(new CombatVector3(0m, 0m, 0.5m), 0.1m))
            ], 4, 0.08m);
            var forwardPose = new CombatWeaponPose(
                CombatVector3.Zero,
                new CombatVector3(1m, 0m, 0m),
                new CombatVector3(0m, 1m, 0m),
                new CombatVector3(0m, 0m, 1m));
            var forwardWindupPose = new CombatWeaponPose(
                new CombatVector3(0m, 0m, -0.3m),
                new CombatVector3(1m, 0m, 0m),
                new CombatVector3(0m, 1m, 0m),
                new CombatVector3(0m, 0m, 1m));
            var defenderProfile = new CombatCollisionProfile([]);
            var executionQuality = CombatWeaponExecutionQualityValidator.ValidateCut(
                new CombatVector3(1m, 0m, 0m),
                new CombatVector3(1m, 0m, 0m),
                3m);

            var blockTimeline = new CombatActionTimelineDefinition(
                new ActionId("second-player.block"),
                durationTicks: 3,
                recoveryTicks: 0,
                activeWindows: [],
                activePhaseStartsAtTick: 1);
            runtime.PlayerActions.SubmitBlockInput(
                secondPlayer.Id,
                new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
                perfectWindow: null,
                blockTimeline: blockTimeline);

            var firstAttackTimeline = CreateActionTimeline(
                "first-player.attack", openTick: 2, closeTick: 3);
            var firstAttack = runtime.Actions.TryScheduleImmediately(
                firstPlayer.Id, CombatScheduledActionKind.Offensive, firstAttackTimeline);

            var setupStep = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(1),
                Array.Empty<CombatImpactResolutionRequest>());
            Assert.True(setupStep.IsSuccess);

            var heldBlock = runtime.PlayerActions.SubmitBlockInput(
                secondPlayer.Id,
                new CombatBlockInputFrame(PressedThisTick: false, IsHeld: true),
                perfectWindow: null,
                blockTimeline: blockTimeline);
            var firstTrack = new CombatWeaponPoseTrack(firstAttackTimeline.ActionId, [
                new CombatWeaponPoseKeyframe(1, forwardWindupPose),
                new CombatWeaponPoseKeyframe(2, forwardPose)
            ]);
            var blockedAttack = runtime.AdvanceAndProcessWeaponGeometryScheduled(
                SimulationDuration.FromTicks(1),
                [new ScheduledCombatWeaponImpactRequest(
                    firstAttack.ActionInstanceId,
                    CreatePlayerImpactRequest(runtime, firstPlayer.Id, secondPlayer.Id),
                    weapon,
                    firstTrack,
                    defenderProfile,
                    defenderBlockIntent: heldBlock.Intent,
                    executionQuality: executionQuality)]);

            Assert.True(blockedAttack.IsSuccess);
            var blockedImpact = Assert.Single(blockedAttack.Value.ImpactBatch);
            Assert.Equal("torso", Assert.Single(blockedImpact.Contacts).DefenderZoneId);
            Assert.Equal(0m, blockedImpact.DefenderImpact.VitalityDamageApplied);
            Assert.True(blockedImpact.DefenderBlockedPosturePressure > 0m);

            var secondPostureAfterBlock =
                runtime.CreateImpactContext(secondPlayer.Id).Value.Resources.Posture.Current;
            Assert.True(secondPostureAfterBlock < initialSecond.Resources.Posture.Current);

            runtime.PlayerActions.SubmitBlockInput(
                secondPlayer.Id,
                new CombatBlockInputFrame(PressedThisTick: false, IsHeld: false),
                perfectWindow: null,
                blockTimeline: blockTimeline);

            var counterAttackTimeline = CreateActionTimeline(
                "second-player.counterattack", openTick: 1, closeTick: 2);
            var counterAttack = runtime.PlayerActions.Submit(
                new CombatActionRequest(counterAttackTimeline.ActionId, secondPlayer.Id),
                CombatScheduledActionKind.Offensive,
                counterAttackTimeline);
            Assert.Equal(CombatActionScheduleStatus.Deferred, counterAttack.Status);

            var counterWindup = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(1),
                Array.Empty<CombatImpactResolutionRequest>());
            Assert.True(counterWindup.IsSuccess);
            Assert.Contains(
                runtime.Actions.GetActiveActions(secondPlayer.Id),
                action => action.ActionInstanceId == counterAttack.ActionInstanceId);

            var landedCounter = runtime.AdvanceAndProcessScheduled(
                SimulationDuration.FromTicks(1),
                [new ScheduledCombatImpactRequest(
                    counterAttack.ActionInstanceId,
                    CreatePlayerImpactRequest(runtime, secondPlayer.Id, firstPlayer.Id))]);

            Assert.True(landedCounter.IsSuccess);
            var counterImpact = Assert.Single(landedCounter.Value.ImpactBatch);
            Assert.True(counterImpact.DefenderImpact.VitalityDamageApplied > 0m);

            var finalFirst = runtime.CreateImpactContext(firstPlayer.Id).Value;
            var finalSecond = runtime.CreateImpactContext(secondPlayer.Id).Value;
            Assert.True(finalFirst.Resources.Vitality.CurrentBar!.Current <
                        initialFirst.Resources.Vitality.CurrentBar!.Current);
            Assert.Equal(initialSecond.Resources.Vitality.CurrentBar!.Current,
                finalSecond.Resources.Vitality.CurrentBar!.Current);
            Assert.Equal(4L, runtime.Now.Tick);
            Assert.Equal(2, runtime.PublishedImpacts.Count);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Published_impact_diagnostics_retain_only_the_most_recent_bounded_history()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
            var attacker = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var defender = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(attacker);
            runtime.PlayerCharacters.Save(defender);
            runtime.RegisterCombatant(new CombatantDefinition(
                attacker.Id,
                CombatantRole.Player,
                attacker.Attributes,
                impactDebtCapacity: 100m,
                impactDebtDecayTimeSeconds: 2m,
                vitalityBarMaximums: [1_000_000m],
                maximumPosture: 1_000_000m));
            runtime.RegisterCombatant(new CombatantDefinition(
                defender.Id,
                CombatantRole.Player,
                defender.Attributes,
                impactDebtCapacity: 100m,
                impactDebtDecayTimeSeconds: 2m,
                vitalityBarMaximums: [1_000_000m],
                maximumPosture: 1_000_000m));

            for (var index = 0; index < 300; index++)
            {
                var request = CreatePlayerImpactRequest(runtime, attacker.Id, defender.Id);
                var result = runtime.AdvanceAndProcess(
                    SimulationDuration.FromTicks(1),
                    [request]);

                Assert.True(result.IsSuccess);
                Assert.Single(result.Value.ImpactBatch);
            }

            Assert.Equal(256, runtime.PublishedImpacts.Count);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    private static CombatActionTimelineDefinition CreateActionTimeline(
        string actionId,
        int openTick = 1,
        int closeTick = 8) =>
        new(
            new ActionId(actionId),
            durationTicks: 10,
            recoveryTicks: 2,
            activeWindows: [new CombatActionTickWindow(openTick, closeTick)],
            activePhaseStartsAtTick: 1);

    [Fact]
    public void Player_character_repository_cannot_delete_a_character_while_its_combat_state_is_registered()
    {
        var path = CreateTemporaryPath();
        try
        {
            using var runtime = new HeadlessCombatRuntime(
                path, 60m, new AllowSafePlayerSaveAuthority());
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            Assert.False(runtime.PlayerCharacters.Delete(player.Id));
            Assert.NotNull(runtime.PlayerCharacters.Load(player.Id));
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Player_character_repository_cannot_bypass_atomic_progression_while_combat_definition_is_attached()
    {
        var path = CreateTemporaryPath();
        try
        {
            using var runtime = new HeadlessCombatRuntime(
                path, 60m, new AllowSafePlayerSaveAuthority());
            var initialAttributes = PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior);
            var player = new PlayerCharacter(
                EntityId.New(), PlayerClass.Warrior, initialAttributes);
            runtime.PlayerCharacters.Save(player);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            Assert.True(player.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);
            var exception = Assert.Throws<InvalidOperationException>(
                () => runtime.PlayerCharacters.Save(player));

            Assert.Contains("atomic progression transaction", exception.Message);
            Assert.Equal(initialAttributes, runtime.PlayerCharacters.Load(player.Id)!.Attributes);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Player_character_cannot_claim_an_existing_enemy_or_roleless_combatant_identity()
    {
        var path = CreateTemporaryPath();
        try
        {
            using var runtime = new HeadlessCombatRuntime(
                path, 60m, new AllowSafePlayerSaveAuthority());
            var attributes = PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior);
            var enemy = new CombatantDefinition(
                EntityId.New(),
                CombatantRole.Enemy,
                attributes,
                impactDebtCapacity: 100m,
                impactDebtDecayTimeSeconds: 2m);
            runtime.RegisterCombatant(enemy);

            var enemyIdentityPlayer = new PlayerCharacter(
                enemy.EntityId, PlayerClass.Warrior, attributes);
            var enemyIdentityException = Assert.Throws<InvalidOperationException>(
                () => runtime.PlayerCharacters.Save(enemyIdentityPlayer));
            Assert.Contains("cannot claim an identity already registered", enemyIdentityException.Message);
            Assert.Null(runtime.PlayerCharacters.Load(enemy.EntityId));

            var rolelessState = CreateState(runtime.Now, postureCurrent: 100m, impactDebt: 0m);
            runtime.RegisterCombatant(rolelessState);
            var rolelessIdentityPlayer = new PlayerCharacter(
                rolelessState.EntityId, PlayerClass.Warrior, attributes);
            var rolelessIdentityException = Assert.Throws<InvalidOperationException>(
                () => runtime.PlayerCharacters.Save(rolelessIdentityPlayer));
            Assert.Contains("cannot claim an identity already registered", rolelessIdentityException.Message);
            Assert.Null(runtime.PlayerCharacters.Load(rolelessState.EntityId));
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Saved_player_identity_requires_explicit_role_for_low_level_temporal_registration()
    {
        var path = CreateTemporaryPath();
        try
        {
            using var runtime = new HeadlessCombatRuntime(
                path, 60m, new AllowSafePlayerSaveAuthority());
            var state = CreateState(runtime.Now, postureCurrent: 100m, impactDebt: 0m);
            var player = new PlayerCharacter(
                state.EntityId,
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);

            var exception = Assert.Throws<InvalidOperationException>(
                () => runtime.RegisterCombatant(state));

            Assert.Contains("low-level registration requires an explicit combatant role", exception.Message);
            Assert.Empty(runtime.AllCombatants);

            runtime.RegisterCombatant(state, CombatantRole.Player);
            Assert.Equal(player.Id, Assert.Single(runtime.AllCombatants).EntityId);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Saved_player_identity_cannot_be_reused_by_an_enemy_combatant()
    {
        var path = CreateTemporaryPath();
        try
        {
            using var runtime = new HeadlessCombatRuntime(
                path, 60m, new AllowSafePlayerSaveAuthority());
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);

            var enemy = new CombatantDefinition(
                player.Id,
                CombatantRole.Enemy,
                player.Attributes,
                impactDebtCapacity: 100m,
                impactDebtDecayTimeSeconds: 2m);

            var exception = Assert.Throws<InvalidOperationException>(
                () => runtime.RegisterCombatant(enemy));

            Assert.Contains("already owned by a saved player character", exception.Message);
            Assert.Empty(runtime.AllCombatants);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    private static HeadlessCombatRuntime CreateRuntimeWithTwoPlayers(
        string path,
        out PlayerCharacter attacker,
        out PlayerCharacter defender)
    {
        var runtime = new HeadlessCombatRuntime(path, ticksPerSecond: 60m);
        attacker = new PlayerCharacter(
            EntityId.New(),
            PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
        defender = new PlayerCharacter(
            EntityId.New(),
            PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
        runtime.PlayerCharacters.Save(attacker);
        runtime.PlayerCharacters.Save(defender);
        runtime.RegisterCombatant(CombatantDefinition.ForPlayer(attacker, 100m, 2m));
        runtime.RegisterCombatant(CombatantDefinition.ForPlayer(defender, 100m, 2m));
        return runtime;
    }

    private static CombatImpactResolutionRequest CreatePlayerImpactRequest(
        HeadlessCombatRuntime runtime,
        EntityId attackerId,
        EntityId defenderId)
    {
        var physical = new DamageTypeId("physical");
        return new CombatImpactResolutionRequest(
            runtime.CreateImpactContext(attackerId).Value,
            runtime.CreateImpactContext(defenderId).Value,
            CombatActionCategory.PlayerNormalAttack,
            [new CombatAttackDamageComponent(
                physical,
                new OffensiveDamageComponentDefinition("scheduled-blade", 100m, []),
                isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile>
            {
                [physical] = new DamageResistanceProfile(physical, 0m, 0m, 0m, 0m, 0m, 0.60m, 1m)
            },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.None,
            wasWithinPerfectWindow: false,
            attackSignatureLog: 0m,
            new ImpactResonanceParameters(100m, 100m, 100m, 100m));
    }

    private static CombatantImpactContext CreateContext(
        CombatTemporalState state,
        CombatantRole role)
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var contracts = new DerivedStatisticsContractFactory().Create(snapshot);
        return new CombatantImpactContext(
            state.EntityId,
            role,
            attributes,
            state.Resources,
            contracts.Defense,
            contracts.Resonance,
            contracts.Offense,
            impactDebt: state.ImpactDebt,
            debtCapacity: state.DebtCapacity,
            debtDecayTimeSeconds: state.DebtDecayTimeSeconds,
            stateRevision: state.Revision);
    }

    private static CombatImpactResolutionRequest CreateImpactRequest(
        CombatantImpactContext attacker,
        CombatantImpactContext defender)
    {
        var physical = new DamageTypeId("arcane");
        return new CombatImpactResolutionRequest(
            attacker,
            defender,
            CombatActionCategory.PlayerNormalAttack,
            [
                new CombatAttackDamageComponent(
                    physical,
                    new OffensiveDamageComponentDefinition("strike", 100m, Array.Empty<AttributeScalingCoefficient>()),
                    isPhysical: false)
            ],
            new Dictionary<DamageTypeId, DamageResistanceProfile>
            {
                [physical] = new DamageResistanceProfile(physical, 0m, 0m, 0m, 0m, 0m, 0.60m, 1m)
            },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, false, false),
            CombatDefenseResponse.None,
            wasWithinPerfectWindow: false,
            attackSignatureLog: 0m,
            new ImpactResonanceParameters(100m, 100m, 100m, 100m));
    }

    private static CombatTemporalState CreateState(
        SimulationInstant now,
        decimal postureCurrent,
        decimal impactDebt)
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var statistics = new DerivedStatisticsContractFactory().Create(snapshot).Resources;
        var resources = new CombatantResourceState(
            new VitalityTrack([
                new ResourcePool(new ResourceId("vitality"), 5_000m, 5_000m)
            ]),
            new ResourcePool(new ResourceId("posture"), postureCurrent, 275m));

        return new CombatTemporalState(
            EntityId.New(),
            resources,
            statistics,
            impactDebt,
            debtCapacity: 100m,
            debtDecayTimeSeconds: 2m,
            lastProcessedAt: now);
    }

    private static string CreateTemporaryPath() =>
        Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "combat-temporal.json");

    private static void DeleteTemporaryDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
    private sealed class AllowSoulRewardAuthority : ISoulRewardAuthority
    {
        public SoulRewardAuthorizationDecision Evaluate(SoulRewardReceipt receipt) =>
            SoulRewardAuthorizationDecision.Authorized(receipt.RewardEventId);
    }

    private sealed class AllowSafePlayerSaveAuthority : IPlayerSaveSafetyAuthority
    {
        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() =>
            PlayerSaveAuthorizationDecision.Authorized();

        public PlayerSaveAuthorizationDecision EvaluateRestSave() =>
            PlayerSaveAuthorizationDecision.Authorized();
    }

    private sealed class DenyCombatCompletionAuthority : IPlayerSaveSafetyAuthority
    {
        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() =>
            PlayerSaveAuthorizationDecision.Rejected("The encounter is still resolving.");

        public PlayerSaveAuthorizationDecision EvaluateRestSave() =>
            PlayerSaveAuthorizationDecision.Rejected("The world state is not safe.");
    }

}
