using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Combat.WeaponArts;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatActionTimelineTests
{
    [Fact]
    public void Execution_advances_through_startup_active_recovery_and_completion()
    {
        var definition = Definition(
            durationTicks: 20,
            recoveryTicks: 8,
            activeWindows: [new CombatActionTickWindow(5, 12)]);
        var execution = CombatActionExecution.Start(definition, currentTick: 100);

        Assert.Equal(CombatActionPhase.Startup, execution.Phase);
        Assert.False(execution.IsHitboxActive);

        execution = execution.AdvanceTo(105);
        Assert.Equal(CombatActionPhase.Active, execution.Phase);
        Assert.True(execution.IsHitboxActive);

        execution = execution.AdvanceTo(113);
        Assert.Equal(CombatActionPhase.Active, execution.Phase);
        Assert.False(execution.IsHitboxActive);

        execution = execution.AdvanceTo(120);
        Assert.Equal(CombatActionPhase.Recovery, execution.Phase);
        Assert.False(execution.IsHitboxActive);

        execution = execution.AdvanceTo(128);
        Assert.Equal(CombatActionPhase.Completed, execution.Phase);
    }

    [Fact]
    public void Multiple_active_windows_keep_one_active_phase_but_only_open_hitbox_in_declared_windows()
    {
        var definition = Definition(
            durationTicks: 30,
            recoveryTicks: 5,
            activeWindows:
            [
                new CombatActionTickWindow(6, 9),
                new CombatActionTickWindow(18, 22)
            ]);
        var execution = CombatActionExecution.Start(definition, 0);

        Assert.Equal(CombatActionPhase.Startup, execution.AdvanceTo(5).Phase);
        var firstWindow = execution.AdvanceTo(7);
        Assert.Equal(CombatActionPhase.Active, firstWindow.Phase);
        Assert.True(firstWindow.IsHitboxActive);

        var gap = execution.AdvanceTo(12);
        Assert.Equal(CombatActionPhase.Active, gap.Phase);
        Assert.False(gap.IsHitboxActive);

        var secondWindow = execution.AdvanceTo(20);
        Assert.Equal(CombatActionPhase.Active, secondWindow.Phase);
        Assert.True(secondWindow.IsHitboxActive);
    }

    [Fact]
    public void Action_without_authored_cancellation_windows_cannot_be_cancelled()
    {
        var execution = CombatActionExecution.Start(
            Definition(20, 5, [new CombatActionTickWindow(4, 10)]),
            10).AdvanceTo(12);

        Assert.False(execution.IsCancellableAt(12));
        Assert.False(execution.TryCancelAt(12, out var cancelled));
        Assert.Null(cancelled);
    }

    [Fact]
    public void Cancellation_is_allowed_only_inside_explicit_window_and_before_recovery()
    {
        var definition = new CombatActionTimelineDefinition(
            new ActionId("combat.test"),
            durationTicks: 20,
            recoveryTicks: 8,
            activeWindows: [new CombatActionTickWindow(5, 12)],
            cancellationWindows: [new CombatActionTickWindow(2, 8)]);
        var execution = CombatActionExecution.Start(definition, 100);

        Assert.False(execution.IsCancellableAt(101));
        Assert.True(execution.IsCancellableAt(105));
        Assert.False(execution.IsCancellableAt(120));

        Assert.True(execution.TryCancelAt(105, out var cancelled));
        Assert.NotNull(cancelled);
        Assert.Equal(CombatActionPhase.Cancelled, cancelled!.Phase);
        Assert.Throws<InvalidOperationException>(() => cancelled.AdvanceTo(106));
    }

    [Fact]
    public void Timeline_cannot_advance_backwards()
    {
        var execution = CombatActionExecution.Start(
            Definition(20, 5, [new CombatActionTickWindow(4, 10)]),
            50);

        Assert.Throws<ArgumentOutOfRangeException>(() => execution.AdvanceTo(49));
    }

    [Fact]
    public void Weapon_art_movement_maps_authored_windows_and_recovery_without_inventing_cancellation_windows()
    {
        var movement = new WeaponArtMovement(
            id: "longsword.test-cut",
            name: "Test Cut",
            category: "Attack",
            provenance: "test",
            startStates: ["VomTag"],
            durationMilliseconds: 1000,
            rootMotionX: 0m,
            rootMotionZ: 0.1m,
            activeWindows: [new ActiveWindow(0.4m, 0.6m)],
            targetSectors: ["torso"],
            vitalityDamage: 10m,
            posturePressure: 12m,
            recoveryMilliseconds: 300,
            collisionProfile: "blade",
            notes: "Test movement.");

        var definition = CombatActionTimelineDefinition.FromWeaponArtMovement(movement);

        Assert.Equal("longsword.test-cut", definition.ActionId.Value);
        Assert.Equal(60, definition.DurationTicks);
        Assert.Equal(18, definition.RecoveryTicks);
        Assert.Empty(definition.CancellationWindows);
        Assert.Equal(24, definition.ActiveWindows[0].OpensAtTick);
        Assert.Equal(36, definition.ActiveWindows[0].ClosesAtTick);
    }

    [Fact]
    public void Invalid_or_out_of_range_windows_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Definition(10, 0, [new CombatActionTickWindow(0, 10)]));

        Assert.Throws<ArgumentException>(() =>
            Definition(10, 0,
            [
                new CombatActionTickWindow(2, 5),
                new CombatActionTickWindow(5, 7)
            ]));
    }

    private static CombatActionTimelineDefinition Definition(
        int durationTicks,
        int recoveryTicks,
        IEnumerable<CombatActionTickWindow> activeWindows) =>
        new(
            new ActionId("combat.test"),
            durationTicks,
            recoveryTicks,
            activeWindows);
}
