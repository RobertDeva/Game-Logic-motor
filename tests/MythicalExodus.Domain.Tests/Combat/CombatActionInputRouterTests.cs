using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatActionInputRouterTests
{
    [Fact]
    public void Generic_combat_command_is_submitted_to_the_encounter_scheduler()
    {
        var (scheduler, router, player) = CreateRouter();
        var timeline = ContactTimeline("player.light-attack");

        var receipt = router.Submit(
            new CombatActionRequest(timeline.ActionId, player),
            CombatScheduledActionKind.Offensive,
            timeline);

        Assert.Equal(CombatActionScheduleStatus.Started, receipt.Status);
        Assert.Equal(CombatScheduledActionKind.Offensive,
            Assert.Single(scheduler.GetActiveActions(player)).Kind);
    }

    [Fact]
    public void Player_submit_defers_without_retaining_the_command_when_an_action_is_committed()
    {
        var (scheduler, router, player) = CreateRouter();
        var committed = NonContactTimeline("player.committed-ability");
        scheduler.TryScheduleImmediately(player, CombatScheduledActionKind.Ability, committed);

        var attack = ContactTimeline("player.attack");
        var receipt = router.Submit(
            new CombatActionRequest(attack.ActionId, player),
            CombatScheduledActionKind.Offensive,
            attack);

        Assert.Equal(CombatActionScheduleStatus.Deferred, receipt.Status);
        Assert.Equal(0, scheduler.GetPendingActionCount(player));
        Assert.Equal(CombatScheduledActionKind.Ability,
            Assert.Single(scheduler.GetActiveActions(player)).Kind);
    }

    [Fact]
    public void Command_action_identifier_must_match_its_authored_timeline()
    {
        var (_, router, player) = CreateRouter();

        Assert.Throws<ArgumentException>(() => router.Submit(
            new CombatActionRequest(new ActionId("player.other-action"), player),
            CombatScheduledActionKind.Offensive,
            ContactTimeline("player.light-attack")));
    }

    [Fact]
    public void Immediate_submission_starts_without_using_the_scheduler_fifo()
    {
        var (scheduler, router, player) = CreateRouter();
        var timeline = NonContactTimeline("player.immediate");

        var receipt = router.SubmitImmediately(
            new CombatActionRequest(timeline.ActionId, player),
            CombatScheduledActionKind.Block,
            timeline);

        Assert.Equal(CombatActionScheduleStatus.Started, receipt.Status);
        Assert.Equal(0, scheduler.GetPendingActionCount(player));
        Assert.Equal(receipt.ActionInstanceId, Assert.Single(scheduler.GetActiveActions(player)).ActionInstanceId);
    }

    [Fact]
    public void Immediate_player_input_can_replace_an_attack_inside_its_authored_cancel_window()
    {
        var (scheduler, router, player) = CreateRouter();
        var attackTimeline = new CombatActionTimelineDefinition(
            new ActionId("player.attack"),
            durationTicks: 10,
            recoveryTicks: 2,
            activeWindows: [new CombatActionTickWindow(2, 8)],
            cancellationWindows: [new CombatActionTickWindow(0, 0)],
            activePhaseStartsAtTick: 2);
        scheduler.TryScheduleImmediately(player, CombatScheduledActionKind.Offensive, attackTimeline);

        var blockTimeline = NonContactTimeline("player.block");
        var receipt = router.SubmitImmediately(
            new CombatActionRequest(blockTimeline.ActionId, player),
            CombatScheduledActionKind.Block,
            blockTimeline);

        Assert.Equal(CombatActionScheduleStatus.Replaced, receipt.Status);
        var active = Assert.Single(scheduler.GetActiveActions(player));
        Assert.Equal(receipt.ActionInstanceId, active.ActionInstanceId);
        Assert.Equal(CombatScheduledActionKind.Block, active.Kind);
        Assert.Equal(0, scheduler.GetPendingActionCount(player));
    }

    [Fact]
    public void Deferred_immediate_submission_is_not_added_to_the_scheduler_fifo()
    {
        var (scheduler, router, player) = CreateRouter();
        scheduler.TryScheduleImmediately(
            player,
            CombatScheduledActionKind.Ability,
            NonContactTimeline("player.committed-ability"));

        var timeline = ContactTimeline("player.attack");
        var receipt = router.SubmitImmediately(
            new CombatActionRequest(timeline.ActionId, player),
            CombatScheduledActionKind.Offensive,
            timeline);

        Assert.Equal(CombatActionScheduleStatus.Deferred, receipt.Status);
        Assert.Equal(0, scheduler.GetPendingActionCount(player));
        Assert.Single(scheduler.GetActiveActions(player));
    }

    [Fact]
    public void Immediate_player_input_cannot_cancel_a_committed_non_attack_action()
    {
        var (scheduler, router, player) = CreateRouter();
        var committedAbility = new CombatActionTimelineDefinition(
            new ActionId("player.committed-ability"),
            durationTicks: 10,
            recoveryTicks: 0,
            activeWindows: [],
            cancellationWindows: [new CombatActionTickWindow(0, 0)],
            activePhaseStartsAtTick: 1);
        scheduler.TryScheduleImmediately(player, CombatScheduledActionKind.Ability, committedAbility);

        var blockTimeline = NonContactTimeline("player.block");
        var receipt = router.SubmitImmediately(
            new CombatActionRequest(blockTimeline.ActionId, player),
            CombatScheduledActionKind.Block,
            blockTimeline);

        Assert.Equal(CombatActionScheduleStatus.Deferred, receipt.Status);
        var active = Assert.Single(scheduler.GetActiveActions(player));
        Assert.Equal(CombatScheduledActionKind.Ability, active.Kind);
        Assert.Equal(0, scheduler.GetPendingActionCount(player));
    }

    [Fact]
    public void Block_press_is_interpreted_and_scheduled_once()
    {
        var (scheduler, router, player) = CreateRouter();
        var timeline = NonContactTimeline("player.block");

        var first = router.SubmitBlockInput(
            player,
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            new CombatPerfectBlockWindow(0, 0),
            timeline);

        Assert.True(first.Intent.StartActionRequested);
        Assert.True(first.Intent.WasActivatedInsidePerfectWindow);
        Assert.Equal(CombatActionScheduleStatus.Started, first.ScheduleReceipt!.Status);
        Assert.Single(scheduler.GetActiveActions(player));

        var held = router.SubmitBlockInput(
            player,
            new CombatBlockInputFrame(PressedThisTick: false, IsHeld: true),
            new CombatPerfectBlockWindow(0, 0),
            timeline);

        Assert.True(held.Intent.IsHeld);
        Assert.False(held.Intent.WasActivatedInsidePerfectWindow);
        Assert.Null(held.ScheduleReceipt);
        Assert.Single(scheduler.GetActiveActions(player));
    }

    [Fact]
    public void Releasing_block_does_not_schedule_another_action_and_clears_held_intent()
    {
        var (scheduler, router, player) = CreateRouter();
        var timeline = NonContactTimeline("player.block");

        router.SubmitBlockInput(
            player,
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            perfectWindow: null,
            blockTimeline: timeline);

        var released = router.SubmitBlockInput(
            player,
            new CombatBlockInputFrame(PressedThisTick: false, IsHeld: false),
            perfectWindow: null,
            blockTimeline: timeline);

        Assert.False(released.Intent.StartActionRequested);
        Assert.False(released.Intent.IsHeld);
        Assert.Null(released.ScheduleReceipt);
        Assert.Single(scheduler.GetActiveActions(player));
    }

    [Fact]
    public void Air_compatible_block_input_can_be_scheduled_during_jump()
    {
        var (scheduler, router, player) = CreateRouter();
        scheduler.TryScheduleImmediately(player, CombatScheduledActionKind.Jump, NonContactTimeline("player.jump"));

        var block = router.SubmitBlockInput(
            player,
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            perfectWindow: null,
            blockTimeline: NonContactTimeline("player.block"),
            concurrency: new CombatActionConcurrencyProfile(IsAirCompatible: true));

        Assert.Equal(CombatActionScheduleStatus.StartedConcurrently, block.ScheduleReceipt!.Status);
        Assert.Equal(2, scheduler.GetActiveActions(player).Count);
    }

    private static (CombatEncounterActionScheduler Scheduler, CombatActionInputRouter Router, EntityId Player)
        CreateRouter()
    {
        var scheduler = new CombatEncounterActionScheduler();
        var player = EntityId.New();
        scheduler.RegisterCombatant(player, CombatantRole.Player);
        return (scheduler, new CombatActionInputRouter(scheduler), player);
    }

    private static CombatActionTimelineDefinition ContactTimeline(string id) =>
        new(
            new ActionId(id),
            durationTicks: 10,
            recoveryTicks: 2,
            activeWindows: [new CombatActionTickWindow(2, 8)],
            activePhaseStartsAtTick: 2);

    private static CombatActionTimelineDefinition NonContactTimeline(string id) =>
        new(
            new ActionId(id),
            durationTicks: 10,
            recoveryTicks: 0,
            activeWindows: [],
            activePhaseStartsAtTick: 1);
}
