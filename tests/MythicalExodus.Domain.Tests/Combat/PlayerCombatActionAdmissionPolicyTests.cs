using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class PlayerCombatActionAdmissionPolicyTests
{
    [Fact]
    public void Latest_pending_attack_replaces_the_previous_one_and_survives_policy_restore()
    {
        var scheduler = CreateScheduler(out var player);
        var policy = new PlayerCombatActionAdmissionPolicy(scheduler);
        scheduler.TryScheduleImmediately(
            player, CombatScheduledActionKind.Ability,
            Timeline("player.committed-ability", durationTicks: 10));

        var firstTimeline = Timeline("player.first-pending-attack");
        var first = policy.Submit(
            new CombatActionRequest(firstTimeline.ActionId, player),
            CombatScheduledActionKind.Offensive,
            firstTimeline);
        var latestTimeline = Timeline("player.latest-pending-attack");
        var latest = policy.Submit(
            new CombatActionRequest(latestTimeline.ActionId, player),
            CombatScheduledActionKind.Offensive,
            latestTimeline);

        Assert.Equal(CombatActionScheduleStatus.Deferred, first.Status);
        Assert.Equal(CombatActionScheduleStatus.Deferred, latest.Status);
        Assert.Equal(1, policy.GetPendingAttackCount(player));

        var restoredScheduler = CombatEncounterActionScheduler.RestoreState(scheduler.CaptureState());
        var restoredPolicy = PlayerCombatActionAdmissionPolicy.Restore(
            restoredScheduler, policy.CaptureState());

        restoredScheduler.AdvanceTo(10);
        restoredPolicy.ProcessAtCurrentInstant();

        var active = Assert.Single(restoredScheduler.GetActiveActions(player));
        Assert.Equal(latest.ActionInstanceId, active.ActionInstanceId);
        Assert.Equal(latestTimeline.ActionId, active.Execution.Definition.ActionId);
        Assert.Equal(0, restoredPolicy.GetPendingAttackCount(player));
    }

    [Fact]
    public void Defense_after_attack_cancellation_window_discards_pending_attack_and_takes_next_priority()
    {
        var scheduler = CreateScheduler(out var player);
        var policy = new PlayerCombatActionAdmissionPolicy(scheduler);
        var activeAttack = new CombatActionTimelineDefinition(
            new ActionId("player.active-attack"),
            durationTicks: 10,
            recoveryTicks: 2,
            activeWindows: [new CombatActionTickWindow(2, 8)],
            cancellationWindows: [new CombatActionTickWindow(0, 2)],
            activePhaseStartsAtTick: 2);
        scheduler.TryScheduleImmediately(
            player, CombatScheduledActionKind.Offensive, activeAttack);
        scheduler.AdvanceTo(4);

        var pendingAttackTimeline = Timeline("player.pending-attack");
        var pendingAttack = policy.Submit(
            new CombatActionRequest(pendingAttackTimeline.ActionId, player),
            CombatScheduledActionKind.Offensive,
            pendingAttackTimeline);
        Assert.Equal(CombatActionScheduleStatus.Deferred, pendingAttack.Status);
        Assert.Equal(1, policy.GetPendingAttackCount(player));

        var blockTimeline = Timeline("player.block");
        var defense = policy.Submit(
            new CombatActionRequest(blockTimeline.ActionId, player),
            CombatScheduledActionKind.Block,
            blockTimeline);

        Assert.Equal(CombatActionScheduleStatus.Deferred, defense.Status);
        Assert.Equal(0, policy.GetPendingAttackCount(player));
        Assert.True(policy.HasPendingCommand(player));

        scheduler.AdvanceTo(12);
        policy.ProcessAtCurrentInstant();

        var active = Assert.Single(scheduler.GetActiveActions(player));
        Assert.Equal(defense.ActionInstanceId, active.ActionInstanceId);
        Assert.Equal(CombatScheduledActionKind.Block, active.Kind);
    }

    [Fact]
    public void Special_ability_has_priority_over_pending_attack_and_discards_it_when_started()
    {
        var scheduler = CreateScheduler(out var player);
        var policy = new PlayerCombatActionAdmissionPolicy(scheduler);
        scheduler.TryScheduleImmediately(
            player, CombatScheduledActionKind.Block,
            Timeline("player.initial-block", durationTicks: 5));

        var attackTimeline = Timeline("player.pending-attack");
        var attack = policy.Submit(
            new CombatActionRequest(attackTimeline.ActionId, player),
            CombatScheduledActionKind.Offensive,
            attackTimeline);
        var abilityTimeline = Timeline("player.priority-ability");
        var ability = policy.Submit(
            new CombatActionRequest(abilityTimeline.ActionId, player),
            CombatScheduledActionKind.Ability,
            abilityTimeline);

        Assert.Equal(CombatActionScheduleStatus.Deferred, attack.Status);
        Assert.Equal(CombatActionScheduleStatus.Deferred, ability.Status);
        Assert.True(policy.HasPendingCommand(player));
        Assert.Equal(1, policy.GetPendingAttackCount(player));

        scheduler.AdvanceTo(5);
        policy.ProcessAtCurrentInstant();

        var active = Assert.Single(scheduler.GetActiveActions(player));
        Assert.Equal(ability.ActionInstanceId, active.ActionInstanceId);
        Assert.Equal(CombatScheduledActionKind.Ability, active.Kind);
        Assert.Equal(0, policy.GetPendingAttackCount(player));
        Assert.False(policy.HasPendingCommand(player));
        Assert.NotEqual(attack.ActionInstanceId, active.ActionInstanceId);
    }

    [Fact]
    public void Latest_non_offensive_command_replaces_the_previous_pending_command()
    {
        var scheduler = CreateScheduler(out var player);
        var policy = new PlayerCombatActionAdmissionPolicy(scheduler);
        scheduler.TryScheduleImmediately(
            player, CombatScheduledActionKind.Ability,
            Timeline("player.committed-ability", durationTicks: 10));

        var firstTimeline = Timeline("player.pending-block");
        var first = policy.Submit(
            new CombatActionRequest(firstTimeline.ActionId, player),
            CombatScheduledActionKind.Block,
            firstTimeline);
        var latestTimeline = Timeline("player.pending-interaction");
        var latest = policy.Submit(
            new CombatActionRequest(latestTimeline.ActionId, player),
            CombatScheduledActionKind.Interaction,
            latestTimeline);

        Assert.Equal(CombatActionScheduleStatus.Deferred, first.Status);
        Assert.Equal(CombatActionScheduleStatus.Deferred, latest.Status);
        var pending = Assert.Single(policy.CaptureState().Combatants);
        Assert.Equal(CombatScheduledActionKind.Interaction, pending.PendingCommand!.Kind);

        scheduler.AdvanceTo(10);
        policy.ProcessAtCurrentInstant();

        var active = Assert.Single(scheduler.GetActiveActions(player));
        Assert.Equal(latest.ActionInstanceId, active.ActionInstanceId);
        Assert.Equal(CombatScheduledActionKind.Interaction, active.Kind);
    }

    [Fact]
    public void Legacy_pending_action_is_preserved_while_its_combatant_is_inactive()
    {
        var scheduler = CreateScheduler(out var player);
        scheduler.TryScheduleImmediately(
            player, CombatScheduledActionKind.Ability,
            Timeline("player.initial-ability"));
        var activeState = scheduler.CaptureState();
        var pendingState = new CombatSchedulerActionState(
            2,
            player.Value,
            CombatScheduledActionKind.Offensive,
            "player.legacy-pending-attack",
            10,
            0,
            1,
            [],
            [],
            null,
            new CombatActionConcurrencyProfile(),
            null,
            null);
        var inactiveState = activeState with
        {
            NextActionInstanceId = 3,
            Combatants = activeState.Combatants
                .Select(combatant => combatant with { IsInactive = true }).ToArray(),
            ActiveActions = Array.Empty<CombatSchedulerActionState>()
        };
        var restored = CombatEncounterActionScheduler.RestoreState(inactiveState);
        var legacyPolicy = LegacyQueuedCombatActionCompatibilityPolicy.Restore(
            new LegacyQueuedCombatActionPolicyState([pendingState]));

        legacyPolicy.ProcessAtCurrentInstant(restored);
        Assert.Equal(1, legacyPolicy.GetPendingCount(player));
        Assert.Empty(restored.GetActiveActions(player));

        restored.SetCombatantActive(player, true);
        legacyPolicy.ProcessAtCurrentInstant(restored);

        Assert.Equal(0, legacyPolicy.GetPendingCount(player));
        var active = Assert.Single(restored.GetActiveActions(player));
        Assert.Equal(2L, active.ActionInstanceId);
        Assert.Equal("player.legacy-pending-attack", active.Execution.Definition.ActionId.Value);
    }

    private static CombatEncounterActionScheduler CreateScheduler(out EntityId player)
    {
        var scheduler = new CombatEncounterActionScheduler();
        player = EntityId.New();
        scheduler.RegisterCombatant(player, CombatantRole.Player);
        return scheduler;
    }

    private static CombatActionTimelineDefinition Timeline(
        string id,
        int durationTicks = 10) =>
        new(
            new ActionId(id),
            durationTicks,
            recoveryTicks: 0,
            activeWindows: [],
            activePhaseStartsAtTick: 1);
}
