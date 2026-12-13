using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatBlockInputInterpreterTests
{
    private readonly CombatBlockInputInterpreter _interpreter = new();
    private readonly CombatDefenseResponseResolver _resolver = new();

    [Fact]
    public void Pressing_Block_inside_perfect_window_marks_perfect_activation()
    {
        var intent = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            currentTick: 120,
            new CombatPerfectBlockWindow(118, 122));

        Assert.True(intent.StartActionRequested);
        Assert.True(intent.IsHeld);
        Assert.True(intent.WasActivatedInsidePerfectWindow);
    }

    [Fact]
    public void Holding_Block_without_a_new_press_does_not_mark_perfect_activation()
    {
        var intent = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: false, IsHeld: true),
            currentTick: 120,
            new CombatPerfectBlockWindow(118, 122));

        Assert.True(intent.StartActionRequested);
        Assert.False(intent.WasActivatedInsidePerfectWindow);
    }

    [Fact]
    public void Pressing_outside_perfect_window_can_block_if_block_action_is_active_at_impact()
    {
        var attack = Attack(CombatAttackClass.Slash, allowsNormal: true, allowsPerfect: true);
        var intent = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            currentTick: 123,
            new CombatPerfectBlockWindow(118, 122));

        var response = _resolver.ResolveAtImpact(
            intent,
            blockIsActiveAtImpact: true,
            attack,
            defenderHasShield: false);

        Assert.True(intent.StartActionRequested);
        Assert.False(intent.WasActivatedInsidePerfectWindow);
        Assert.Equal(CombatDefenseResponse.NormalBlock, response);
    }

    [Fact]
    public void Pressing_outside_perfect_window_does_not_block_if_startup_has_not_finished_before_impact()
    {
        var attack = Attack(CombatAttackClass.Slash, allowsNormal: true, allowsPerfect: true);
        var intent = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            currentTick: 110,
            new CombatPerfectBlockWindow(118, 122));

        var response = _resolver.ResolveAtImpact(
            intent,
            blockIsActiveAtImpact: false,
            attack,
            defenderHasShield: false);

        Assert.True(intent.StartActionRequested);
        Assert.Equal(CombatDefenseResponse.None, response);
    }

    [Fact]
    public void Holding_Block_through_perfect_window_does_not_become_perfect_without_activation_edge()
    {
        var attack = Attack(CombatAttackClass.Slash, allowsNormal: true, allowsPerfect: true);
        var intent = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: false, IsHeld: true),
            currentTick: 120,
            new CombatPerfectBlockWindow(118, 122));

        var response = _resolver.ResolveAtImpact(
            intent,
            blockIsActiveAtImpact: true,
            attack,
            defenderHasShield: false);

        Assert.Equal(CombatDefenseResponse.NormalBlock, response);
    }

    [Fact]
    public void Block_action_against_thrust_without_shield_is_valid_but_does_not_block_the_impact()
    {
        var thrust = Attack(CombatAttackClass.Thrust, allowsNormal: true, allowsPerfect: true);
        var intent = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            currentTick: 110,
            perfectWindow: null);

        var response = _resolver.ResolveAtImpact(
            intent,
            blockIsActiveAtImpact: true,
            thrust,
            defenderHasShield: false);

        Assert.True(intent.StartActionRequested);
        Assert.True(intent.IsHeld);
        Assert.Equal(CombatDefenseResponse.None, response);
    }

    [Fact]
    public void Normal_block_against_thrust_is_effective_with_shield()
    {
        var thrust = Attack(CombatAttackClass.Thrust, allowsNormal: true, allowsPerfect: true);
        var intent = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            currentTick: 110,
            perfectWindow: null);

        var response = _resolver.ResolveAtImpact(
            intent,
            blockIsActiveAtImpact: true,
            thrust,
            defenderHasShield: true);

        Assert.Equal(CombatDefenseResponse.NormalBlock, response);
    }

    [Fact]
    public void Perfect_block_against_thrust_does_not_require_shield()
    {
        var thrust = Attack(CombatAttackClass.Thrust, allowsNormal: true, allowsPerfect: true);
        var intent = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: false),
            currentTick: 120,
            new CombatPerfectBlockWindow(120, 120));

        var response = _resolver.ResolveAtImpact(
            intent,
            blockIsActiveAtImpact: false,
            thrust,
            defenderHasShield: false);

        Assert.Equal(CombatDefenseResponse.PerfectBlock, response);
    }

    [Fact]
    public void Block_action_can_start_even_when_attack_does_not_allow_a_block_response()
    {
        var sweep = Attack(CombatAttackClass.Sweep, allowsNormal: false, allowsPerfect: false);
        var intent = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            currentTick: 120,
            new CombatPerfectBlockWindow(118, 122));

        var response = _resolver.ResolveAtImpact(
            intent,
            blockIsActiveAtImpact: true,
            sweep,
            defenderHasShield: true);

        Assert.True(intent.StartActionRequested);
        Assert.Equal(CombatDefenseResponse.None, response);
    }

    private static CombatAttackResponseDefinition Attack(
        CombatAttackClass attackClass,
        bool allowsNormal,
        bool allowsPerfect) =>
        new(attackClass, allowsNormal, allowsPerfect);
}
