using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatBlockInputInterpreterTests
{
    private readonly CombatBlockInputInterpreter _interpreter = new();

    [Fact]
    public void Pressing_Block_inside_perfect_window_resolves_perfect_block()
    {
        var attack = new CombatAttackResponseDefinition(
            CombatAttackClass.Thrust,
            allowsNormalBlock: true,
            allowsPerfectBlock: true);

        var result = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            currentTick: 120,
            new CombatPerfectBlockWindow(118, 122),
            attack,
            defenderHasShield: false);

        Assert.Equal(CombatDefenseResponse.PerfectBlock, result);
    }

    [Fact]
    public void Holding_Block_without_a_new_press_never_upgrades_to_perfect_block()
    {
        var attack = new CombatAttackResponseDefinition(
            CombatAttackClass.Slash,
            allowsNormalBlock: true,
            allowsPerfectBlock: true);

        var result = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: false, IsHeld: true),
            currentTick: 120,
            new CombatPerfectBlockWindow(118, 122),
            attack,
            defenderHasShield: false);

        Assert.Equal(CombatDefenseResponse.NormalBlock, result);
    }

    [Fact]
    public void A_press_outside_the_perfect_window_is_not_a_normal_block_without_hold()
    {
        var attack = new CombatAttackResponseDefinition(
            CombatAttackClass.Slash,
            allowsNormalBlock: true,
            allowsPerfectBlock: true);

        var result = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: false),
            currentTick: 123,
            new CombatPerfectBlockWindow(118, 122),
            attack,
            defenderHasShield: false);

        Assert.Equal(CombatDefenseResponse.None, result);
    }

    [Fact]
    public void A_press_outside_the_perfect_window_can_be_a_normal_block_when_held()
    {
        var attack = new CombatAttackResponseDefinition(
            CombatAttackClass.Slash,
            allowsNormalBlock: true,
            allowsPerfectBlock: true);

        var result = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            currentTick: 123,
            new CombatPerfectBlockWindow(118, 122),
            attack,
            defenderHasShield: false);

        Assert.Equal(CombatDefenseResponse.NormalBlock, result);
    }

    [Fact]
    public void Normal_block_against_thrust_requires_a_shield_but_perfect_block_does_not()
    {
        var attack = new CombatAttackResponseDefinition(
            CombatAttackClass.Thrust,
            allowsNormalBlock: true,
            allowsPerfectBlock: true);

        var normalWithoutShield = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: false, IsHeld: true),
            currentTick: 120,
            perfectWindow: null,
            attack,
            defenderHasShield: false);
        var perfectWithoutShield = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: false),
            currentTick: 120,
            new CombatPerfectBlockWindow(120, 120),
            attack,
            defenderHasShield: false);

        Assert.Equal(CombatDefenseResponse.None, normalWithoutShield);
        Assert.Equal(CombatDefenseResponse.PerfectBlock, perfectWithoutShield);
    }

    [Fact]
    public void Attack_content_can_forbid_both_block_responses()
    {
        var attack = new CombatAttackResponseDefinition(
            CombatAttackClass.Sweep,
            allowsNormalBlock: false,
            allowsPerfectBlock: false);

        var result = _interpreter.Interpret(
            new CombatBlockInputFrame(PressedThisTick: true, IsHeld: true),
            currentTick: 120,
            new CombatPerfectBlockWindow(118, 122),
            attack,
            defenderHasShield: true);

        Assert.Equal(CombatDefenseResponse.None, result);
    }
}
