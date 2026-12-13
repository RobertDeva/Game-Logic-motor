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
        scheduler.Schedule(player, CombatScheduledActionKind.Dodge, NonContact("dodge"));

        var attack = scheduler.Schedule(
            player,
            CombatScheduledActionKind.Offensive,
            Contact("attack"),
            new CombatActionConcurrencyProfile(IsDodgeCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, attack.Status);
        Assert.Equal(2, scheduler.GetActiveActions(player).Count);
    }

    [Fact]
    public void Dodge_can_start_concurrently_when_compatible_offensive_action_is_already_active()
    {
        var scheduler = CreateScheduler(out var player);
        scheduler.Schedule(
            player,
            CombatScheduledActionKind.Offensive,
            Contact("attack"),
            new CombatActionConcurrencyProfile(IsDodgeCompatible: true));

        var dodge = scheduler.Schedule(player, CombatScheduledActionKind.Dodge, NonContact("dodge"));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, dodge.Status);
        Assert.Equal(2, scheduler.GetActiveActions(player).Count);
    }

    [Fact]
    public void Air_compatible_action_can_start_after_jump_and_jump_can_start_after_air_compatible_action()
    {
        var jumpFirst = CreateScheduler(out var firstPlayer);
        jumpFirst.Schedule(firstPlayer, CombatScheduledActionKind.Jump, NonContact("jump"));
        var aerialBlock = jumpFirst.Schedule(
            firstPlayer,
            CombatScheduledActionKind.Block,
            NonContact("air-block"),
            new CombatActionConcurrencyProfile(IsAirCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, aerialBlock.Status);

        var actionFirst = CreateScheduler(out var secondPlayer);
        actionFirst.Schedule(
            secondPlayer,
            CombatScheduledActionKind.Block,
            NonContact("air-block"),
            new CombatActionConcurrencyProfile(IsAirCompatible: true));
        var jump = actionFirst.Schedule(secondPlayer, CombatScheduledActionKind.Jump, NonContact("jump"));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, jump.Status);
        Assert.Equal(2, actionFirst.GetActiveActions(secondPlayer).Count);
    }

    [Fact]
    public void Run_compatibility_is_independent_of_submission_order()
    {
        var runFirst = CreateScheduler(out var firstPlayer);
        runFirst.Schedule(firstPlayer, CombatScheduledActionKind.Run, NonContact("run"));
        var runningAttack = runFirst.Schedule(
            firstPlayer,
            CombatScheduledActionKind.Offensive,
            Contact("running-attack"),
            new CombatActionConcurrencyProfile(IsRunCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, runningAttack.Status);

        var attackFirst = CreateScheduler(out var secondPlayer);
        attackFirst.Schedule(
            secondPlayer,
            CombatScheduledActionKind.Offensive,
            Contact("running-attack"),
            new CombatActionConcurrencyProfile(IsRunCompatible: true));
        var run = attackFirst.Schedule(secondPlayer, CombatScheduledActionKind.Run, NonContact("run"));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, run.Status);
        Assert.Equal(2, attackFirst.GetActiveActions(secondPlayer).Count);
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
