using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatEncounterActionSchedulerTests
{
    [Fact]
    public void Two_player_combatants_advance_independent_actions_on_the_same_encounter_clock()
    {
        var scheduler = new CombatEncounterActionScheduler();
        var firstPlayer = EntityId.New();
        var secondPlayer = EntityId.New();
        scheduler.RegisterCombatant(firstPlayer, CombatantRole.Player);
        scheduler.RegisterCombatant(secondPlayer, CombatantRole.Player);

        var first = scheduler.Schedule(
            firstPlayer,
            CombatScheduledActionKind.Offensive,
            AttackTimeline("player-one.attack"));
        var second = scheduler.Schedule(
            secondPlayer,
            CombatScheduledActionKind.Offensive,
            AttackTimeline("player-two.attack"));

        Assert.Equal(CombatActionScheduleStatus.Started, first.Status);
        Assert.Equal(CombatActionScheduleStatus.Started, second.Status);
        Assert.NotEqual(first.ActionInstanceId, second.ActionInstanceId);

        scheduler.AdvanceTo(3);

        var firstAction = Assert.Single(scheduler.GetActiveActions(firstPlayer));
        var secondAction = Assert.Single(scheduler.GetActiveActions(secondPlayer));
        Assert.Equal(3L, firstAction.Execution.CurrentTick);
        Assert.Equal(3L, secondAction.Execution.CurrentTick);
        Assert.Equal(CombatActionPhase.Active, firstAction.Execution.Phase);
        Assert.Equal(CombatActionPhase.Active, secondAction.Execution.Phase);
    }

    [Fact]
    public void Deactivating_one_combatant_clears_only_that_instances_action_state()
    {
        var scheduler = new CombatEncounterActionScheduler();
        var first = EntityId.New();
        var second = EntityId.New();
        scheduler.RegisterCombatant(first, CombatantRole.Player);
        scheduler.RegisterCombatant(second, CombatantRole.Enemy);

        var firstAction = scheduler.Schedule(
            first, CombatScheduledActionKind.Offensive, AttackTimeline("first.attack"));
        var secondAction = scheduler.Schedule(
            second, CombatScheduledActionKind.Offensive, AttackTimeline("second.attack"));

        scheduler.SetCombatantActive(first, false);
        scheduler.AdvanceTo(3);

        Assert.Empty(scheduler.GetActiveActions(first));
        var surviving = Assert.Single(scheduler.GetActiveActions(second));
        Assert.Equal(secondAction.ActionInstanceId, surviving.ActionInstanceId);
        Assert.Equal(3L, surviving.Execution.CurrentTick);
        Assert.NotEqual(firstAction.ActionInstanceId, surviving.ActionInstanceId);
    }

    [Fact]
    public void Compatible_offensive_action_runs_concurrently_with_dodge_without_cancelling_it()
    {
        var scheduler = CreateScheduler(CombatantRole.Player, out var player);
        var dodge = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Dodge,
            NonContactTimeline("player.dodge", durationTicks: 12));
        var attack = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Offensive,
            AttackTimeline("player.attack"),
            new CombatActionConcurrencyProfile(IsDodgeCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.Started, dodge.Status);
        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, attack.Status);
        Assert.Equal(2, scheduler.GetActiveActions(player).Count);

        var forbiddenBlock = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Block,
            NonContactTimeline("player.block", 6));
        Assert.Equal(CombatActionScheduleStatus.Rejected, forbiddenBlock.Status);
    }

    [Fact]
    public void Jump_allows_air_compatible_block_but_rejects_consumables()
    {
        var scheduler = CreateScheduler(CombatantRole.Player, out var player);
        var jump = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Jump,
            NonContactTimeline("player.jump", durationTicks: 20));
        var block = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Block,
            NonContactTimeline("player.block", durationTicks: 8),
            new CombatActionConcurrencyProfile(IsAirCompatible: true));
        var consumable = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Consumable,
            NonContactTimeline("player.potion", durationTicks: 10));

        Assert.Equal(CombatActionScheduleStatus.Started, jump.Status);
        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, block.Status);
        Assert.Equal(CombatActionScheduleStatus.Rejected, consumable.Status);
        Assert.Equal(2, scheduler.GetActiveActions(player).Count);
    }

    [Fact]
    public void Run_allows_compatible_attacks_and_consumables_but_consumables_do_not_overlap_attacks()
    {
        var attackScheduler = CreateScheduler(CombatantRole.Player, out var attacker);
        var run = attackScheduler.Schedule(
            attacker,
            CombatScheduledActionKind.Run,
            NonContactTimeline("player.run", durationTicks: 30));
        var attack = attackScheduler.Schedule(
            attacker,
            CombatScheduledActionKind.Offensive,
            AttackTimeline("player.running-attack"),
            new CombatActionConcurrencyProfile(IsRunCompatible: true));
        var blockedPotion = attackScheduler.Schedule(
            attacker,
            CombatScheduledActionKind.Consumable,
            NonContactTimeline("player.blocked-potion", durationTicks: 12),
            new CombatActionConcurrencyProfile(IsRunCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.Started, run.Status);
        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, attack.Status);
        Assert.Equal(CombatActionScheduleStatus.Rejected, blockedPotion.Status);

        var consumableScheduler = CreateScheduler(CombatantRole.Player, out var runner);
        consumableScheduler.Schedule(
            runner,
            CombatScheduledActionKind.Run,
            NonContactTimeline("runner.run", durationTicks: 30));
        var potion = consumableScheduler.Schedule(
            runner,
            CombatScheduledActionKind.Consumable,
            NonContactTimeline("runner.potion", durationTicks: 12),
            new CombatActionConcurrencyProfile(IsRunCompatible: true));
        var queuedAttack = consumableScheduler.Schedule(
            runner,
            CombatScheduledActionKind.Offensive,
            AttackTimeline("runner.attack"),
            new CombatActionConcurrencyProfile(IsRunCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, potion.Status);
        Assert.Equal(CombatActionScheduleStatus.Queued, queuedAttack.Status);
        Assert.Equal(2, consumableScheduler.GetActiveActions(runner).Count);
    }

    [Fact]
    public void Incompatible_action_waits_until_jump_finishes_then_starts_on_that_tick()
    {
        var scheduler = CreateScheduler(CombatantRole.Player, out var player);
        scheduler.Schedule(
            player,
            CombatScheduledActionKind.Jump,
            NonContactTimeline("player.jump", durationTicks: 3, recoveryTicks: 1));

        var attack = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Offensive,
            AttackTimeline("player.attack"));

        Assert.Equal(CombatActionScheduleStatus.Queued, attack.Status);
        Assert.Equal(1, scheduler.GetPendingActionCount(player));

        scheduler.AdvanceTo(4);

        var active = Assert.Single(scheduler.GetActiveActions(player));
        Assert.Equal(attack.ActionInstanceId, active.ActionInstanceId);
        Assert.Equal(4L, active.Execution.StartedAtTick);
        Assert.Equal(0, scheduler.GetPendingActionCount(player));
    }

    [Fact]
    public void Player_can_replace_an_action_only_inside_its_authored_cancellation_window()
    {
        var scheduler = CreateScheduler(CombatantRole.Player, out var player);
        scheduler.Schedule(
            player,
            CombatScheduledActionKind.Offensive,
            AttackTimeline(
                "player.attack",
                durationTicks: 8,
                recoveryTicks: 4,
                cancellationWindows: [new CombatActionTickWindow(0, 0)]));

        var block = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Block,
            NonContactTimeline("player.block", 6));

        Assert.Equal(CombatActionScheduleStatus.Replaced, block.Status);
        var active = Assert.Single(scheduler.GetActiveActions(player));
        Assert.Equal(block.ActionInstanceId, active.ActionInstanceId);
        Assert.Equal(CombatScheduledActionKind.Block, active.Kind);
    }

    [Fact]
    public void Enemy_action_commitment_is_not_cancelled_by_a_player_style_response()
    {
        var scheduler = CreateScheduler(CombatantRole.Enemy, out var enemy);
        scheduler.Schedule(
            enemy,
            CombatScheduledActionKind.Offensive,
            AttackTimeline(
                "enemy.attack",
                durationTicks: 8,
                recoveryTicks: 4,
                cancellationWindows: [new CombatActionTickWindow(0, 0)]));

        var block = scheduler.Schedule(
            enemy,
            CombatScheduledActionKind.Block,
            NonContactTimeline("enemy.block", 6));

        Assert.Equal(CombatActionScheduleStatus.Queued, block.Status);
        Assert.Single(scheduler.GetActiveActions(enemy));

        scheduler.AdvanceTo(12);

        var active = Assert.Single(scheduler.GetActiveActions(enemy));
        Assert.Equal(block.ActionInstanceId, active.ActionInstanceId);
        Assert.Equal(12L, active.Execution.StartedAtTick);
    }

    [Fact]
    public void Action_in_recovery_cannot_be_cancelled_and_replacement_waits_for_completion()
    {
        var scheduler = CreateScheduler(CombatantRole.Player, out var player);
        scheduler.Schedule(
            player,
            CombatScheduledActionKind.Offensive,
            AttackTimeline(
                "player.attack",
                durationTicks: 4,
                recoveryTicks: 4,
                cancellationWindows: [new CombatActionTickWindow(0, 2)]));

        scheduler.AdvanceTo(5);
        var block = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Block,
            NonContactTimeline("player.block", 6));

        Assert.Equal(CombatActionScheduleStatus.Queued, block.Status);
        scheduler.AdvanceTo(8);
        Assert.Equal(block.ActionInstanceId, Assert.Single(scheduler.GetActiveActions(player)).ActionInstanceId);
    }

    [Fact]
    public void Scheduler_state_round_trips_active_and_pending_actions_without_changing_their_order()
    {
        var scheduler = CreateScheduler(CombatantRole.Player, out var player);
        var jump = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Jump,
            NonContactTimeline("player.jump", durationTicks: 5, recoveryTicks: 1));
        var queued = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Offensive,
            AttackTimeline("player.attack"));

        scheduler.AdvanceTo(2);
        var serialized = System.Text.Json.JsonSerializer.Serialize(scheduler.CaptureState());
        var restoredState = System.Text.Json.JsonSerializer.Deserialize<CombatEncounterActionSchedulerState>(serialized)!;
        var restored = CombatEncounterActionScheduler.RestoreState(restoredState);

        Assert.Equal(scheduler.CurrentTick, restored.CurrentTick);
        var expectedBefore = Assert.Single(scheduler.GetActiveActions(player));
        var actualBefore = Assert.Single(restored.GetActiveActions(player));
        Assert.Equal(expectedBefore.ActionInstanceId, actualBefore.ActionInstanceId);
        Assert.Equal(expectedBefore.Execution.StartedAtTick, actualBefore.Execution.StartedAtTick);
        Assert.Equal(expectedBefore.Execution.CurrentTick, actualBefore.Execution.CurrentTick);
        Assert.Equal(expectedBefore.Execution.Definition.ActionId, actualBefore.Execution.Definition.ActionId);
        Assert.Equal(scheduler.GetPendingActionCount(player), restored.GetPendingActionCount(player));

        scheduler.AdvanceTo(6);
        restored.AdvanceTo(6);

        var expected = Assert.Single(scheduler.GetActiveActions(player));
        var actual = Assert.Single(restored.GetActiveActions(player));
        Assert.Equal(queued.ActionInstanceId, expected.ActionInstanceId);
        Assert.Equal(expected.ActionInstanceId, actual.ActionInstanceId);
        Assert.Equal(expected.CombatantId, actual.CombatantId);
        Assert.Equal(expected.Kind, actual.Kind);
        Assert.Equal(expected.Execution.StartedAtTick, actual.Execution.StartedAtTick);
        Assert.Equal(expected.Execution.CurrentTick, actual.Execution.CurrentTick);
        Assert.Equal(expected.Execution.Phase, actual.Execution.Phase);
        Assert.Equal(expected.Execution.Definition.ActionId, actual.Execution.Definition.ActionId);
        Assert.Equal(1L, jump.ActionInstanceId);
    }

    [Fact]
    public void Encounter_clock_cannot_move_backwards()
    {
        var scheduler = new CombatEncounterActionScheduler(initialTick: 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.AdvanceTo(9));
    }

    private static CombatEncounterActionScheduler CreateScheduler(
        CombatantRole role,
        out EntityId combatant)
    {
        var scheduler = new CombatEncounterActionScheduler();
        combatant = EntityId.New();
        scheduler.RegisterCombatant(combatant, role);
        return scheduler;
    }

    private static CombatActionTimelineDefinition AttackTimeline(
        string id,
        int durationTicks = 12,
        int recoveryTicks = 4,
        IEnumerable<CombatActionTickWindow>? cancellationWindows = null) =>
        new(
            new ActionId(id),
            durationTicks,
            recoveryTicks,
            [new CombatActionTickWindow(2, durationTicks - 2)],
            cancellationWindows,
            activePhaseStartsAtTick: 2);

    private static CombatActionTimelineDefinition NonContactTimeline(
        string id,
        int durationTicks,
        int recoveryTicks = 0) =>
        new(
            new ActionId(id),
            durationTicks,
            recoveryTicks,
            Array.Empty<CombatActionTickWindow>(),
            activePhaseStartsAtTick: 1);
}
