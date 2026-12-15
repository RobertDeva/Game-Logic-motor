using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatActionConcurrencyOrderTests
{
    [Fact]
    public void Offensive_action_can_start_concurrently_when_dodge_is_already_active()
    {
        var scheduler = CreateScheduler(out var player);
        scheduler.TryScheduleImmediately(player, CombatScheduledActionKind.Dodge, NonContact("dodge"));

        var attack = scheduler.TryScheduleImmediately(
            player,
            CombatScheduledActionKind.Offensive,
            Contact("attack"),
            new CombatActionConcurrencyProfile(IsDodgeCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, attack.Status);
        Assert.Equal(2, scheduler.GetActiveActions(player).Count);
    }

    [Fact]
    public void Dodge_does_not_start_concurrently_when_the_offensive_action_started_first()
    {
        var scheduler = CreateScheduler(out var player);
        scheduler.TryScheduleImmediately(
            player,
            CombatScheduledActionKind.Offensive,
            Contact("attack"),
            new CombatActionConcurrencyProfile(IsDodgeCompatible: true));

        var dodge = scheduler.TryScheduleImmediately(player, CombatScheduledActionKind.Dodge, NonContact("dodge"));

        Assert.Equal(CombatActionScheduleStatus.Deferred, dodge.Status);
        Assert.Single(scheduler.GetActiveActions(player));

        scheduler.AdvanceTo(12);

        Assert.Empty(scheduler.GetActiveActions(player));
    }

    [Fact]
    public void Air_compatible_action_can_start_after_jump_and_jump_can_start_after_air_compatible_action()
    {
        var jumpFirst = CreateScheduler(out var firstPlayer);
        jumpFirst.TryScheduleImmediately(firstPlayer, CombatScheduledActionKind.Jump, NonContact("jump"));
        var aerialBlock = jumpFirst.TryScheduleImmediately(
            firstPlayer,
            CombatScheduledActionKind.Block,
            NonContact("air-block"),
            new CombatActionConcurrencyProfile(IsAirCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, aerialBlock.Status);

        var actionFirst = CreateScheduler(out var secondPlayer);
        actionFirst.TryScheduleImmediately(
            secondPlayer,
            CombatScheduledActionKind.Block,
            NonContact("air-block"),
            new CombatActionConcurrencyProfile(IsAirCompatible: true));
        var jump = actionFirst.TryScheduleImmediately(secondPlayer, CombatScheduledActionKind.Jump, NonContact("jump"));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, jump.Status);
        Assert.Equal(2, actionFirst.GetActiveActions(secondPlayer).Count);
    }

    [Fact]
    public void Run_compatibility_only_allows_attack_input_after_run_has_started()
    {
        var runFirst = CreateScheduler(out var firstPlayer);
        runFirst.TryScheduleImmediately(firstPlayer, CombatScheduledActionKind.Run, NonContact("run"));
        var runningAttack = runFirst.TryScheduleImmediately(
            firstPlayer,
            CombatScheduledActionKind.Offensive,
            Contact("running-attack"),
            new CombatActionConcurrencyProfile(IsRunCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, runningAttack.Status);

        var attackFirst = CreateScheduler(out var secondPlayer);
        attackFirst.TryScheduleImmediately(
            secondPlayer,
            CombatScheduledActionKind.Offensive,
            Contact("running-attack"),
            new CombatActionConcurrencyProfile(IsRunCompatible: true));
        var run = attackFirst.TryScheduleImmediately(secondPlayer, CombatScheduledActionKind.Run, NonContact("run"));

        Assert.Equal(CombatActionScheduleStatus.Deferred, run.Status);
        Assert.Single(attackFirst.GetActiveActions(secondPlayer));

        attackFirst.AdvanceTo(12);

        Assert.Empty(attackFirst.GetActiveActions(secondPlayer));
    }

    [Fact]
    public void Hook_traversal_does_not_start_during_an_attack_that_started_first()
    {
        var scheduler = CreateScheduler(out var player);
        scheduler.TryScheduleImmediately(
            player,
            CombatScheduledActionKind.Offensive,
            Contact("hook-compatible-attack"),
            new CombatActionConcurrencyProfile(IsHookCompatible: true));

        var hook = scheduler.TryScheduleImmediately(
            player,
            CombatScheduledActionKind.HookTraversal,
            NonContact("hook-traversal"));

        Assert.Equal(CombatActionScheduleStatus.Deferred, hook.Status);
        Assert.Single(scheduler.GetActiveActions(player));
    }

    private static CombatEncounterActionScheduler CreateScheduler(out EntityId player)
    {
        var scheduler = new CombatEncounterActionScheduler();
        player = EntityId.New();
        scheduler.RegisterCombatant(player, CombatantRole.Player);
        return scheduler;
    }

    private static CombatActionTimelineDefinition Contact(string id) =>
        new(
            new ActionId(id),
            durationTicks: 10,
            recoveryTicks: 2,
            activeWindows: [new CombatActionTickWindow(2, 8)],
            activePhaseStartsAtTick: 2);

    private static CombatActionTimelineDefinition NonContact(string id) =>
        new(
            new ActionId(id),
            durationTicks: 10,
            recoveryTicks: 0,
            activeWindows: [],
            activePhaseStartsAtTick: 1);
}
