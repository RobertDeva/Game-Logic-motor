using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class PerfectBlockCoordinatorTests
{
    private static CombatantResourceState CreateState(string prefix, decimal posture) =>
        new(
            new VitalityTrack(new[]
            {
                new ResourcePool(new ResourceId($"{prefix}-vitality"), 100m, 100m)
            }),
            new ResourcePool(new ResourceId($"{prefix}-posture"), posture, 100m));

    private static ImpactResonanceParameters Parameters() =>
        new(100m, 10m, 20m, 100m);

    private static ImpactRecipientProfile Recipient() =>
        new(20m, debtCapacity: 100m, debtDecayTimeSeconds: 2m);

    private static ImpactResonanceInput PlayerPerfectBlock() =>
        new(100m, 10m, 0m, ImpactGuardKind.PlayerPerfectBlock, Recipient(), Recipient());

    private static ImpactResonanceInput EnemyPerfectBlock() =>
        new(100m, 10m, 0m, ImpactGuardKind.EnemyPerfectBlock, Recipient());

    [Fact]
    public void Player_perfect_block_applies_ten_percent_to_player_and_ninety_percent_to_attacker_once()
    {
        var defender = CreateState("player", 0m);
        var attacker = CreateState("enemy", 0m);
        var coordinator = new PerfectBlockCoordinator(new ImpactResonanceCalculator(Parameters()));

        var result = coordinator.Resolve(new PerfectBlockInput(
            true, true, defender, attacker, PlayerPerfectBlock()));

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, result.Value.DefenderResources.Posture.Current);
        Assert.Equal(90m, result.Value.AttackerResources!.Posture.Current);
        Assert.Equal(10m, result.Value.Resonance.DefenderAssignedPressure);
        Assert.Equal(90m, result.Value.Resonance.AttackerAssignedPressure);
        Assert.Equal(0m, result.Value.Resonance.DiscardedPressure);
        Assert.Equal(100m, defender.Posture.Current);
        Assert.Equal(100m, attacker.Posture.Current);
    }

    [Fact]
    public void Enemy_perfect_block_applies_ten_percent_to_enemy_and_discards_ninety_percent()
    {
        var defender = CreateState("enemy", 0m);
        var coordinator = new PerfectBlockCoordinator(new ImpactResonanceCalculator(Parameters()));

        var result = coordinator.Resolve(new PerfectBlockInput(
            true, true, defender, null, EnemyPerfectBlock()));

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, result.Value.DefenderResources.Posture.Current);
        Assert.Null(result.Value.AttackerResources);
        Assert.Equal(0m, result.Value.Resonance.AttackerAssignedPressure);
        Assert.Equal(90m, result.Value.Resonance.DiscardedPressure);
    }

    [Fact]
    public void Incompatible_attack_is_rejected_before_any_resource_transition()
    {
        var defender = CreateState("player", 0m);
        var result = new PerfectBlockCoordinator(new ImpactResonanceCalculator(Parameters()))
            .Resolve(new PerfectBlockInput(false, true, defender, CreateState("enemy", 0m), PlayerPerfectBlock()));

        Assert.True(result.IsFailure);
        Assert.Equal("combat.perfect_block.incompatible_attack", result.Error!.Code);
        Assert.Equal(0m, defender.Posture.Current);
    }

    [Fact]
    public void Response_outside_perfect_window_is_rejected()
    {
        var result = new PerfectBlockCoordinator(new ImpactResonanceCalculator(Parameters()))
            .Resolve(new PerfectBlockInput(true, false, CreateState("player", 0m),
                CreateState("enemy", 0m), PlayerPerfectBlock()));

        Assert.True(result.IsFailure);
        Assert.Equal("combat.perfect_block.outside_window", result.Error!.Code);
    }

    [Fact]
    public void Normal_block_kind_cannot_enter_perfect_block_coordinator()
    {
        var normalBlock = new ImpactResonanceInput(
            100m, 10m, 0m, ImpactGuardKind.NormalBlock, Recipient());
        var result = new PerfectBlockCoordinator(new ImpactResonanceCalculator(Parameters()))
            .Resolve(new PerfectBlockInput(true, true, CreateState("player", 0m), null, normalBlock));

        Assert.True(result.IsFailure);
        Assert.Equal("combat.perfect_block.invalid_guard_kind", result.Error!.Code);
    }
}
