using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatWeaponExecutionQualityValidatorTests
{
    [Theory]
    [InlineData(2.0, 0.65)]
    [InlineData(2.5, 0.65)]
    [InlineData(2.999, 0.65)]
    [InlineData(3.0, 1.0)]
    [InlineData(4.0, 1.0)]
    public void Cut_uses_normative_speed_thresholds(decimal speed, decimal expectedMultiplier)
    {
        var result = CombatWeaponExecutionQualityValidator.ValidateCut(
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(1m, 0m, 0m),
            speed);

        Assert.True(result.IsValid);
        Assert.Equal(expectedMultiplier, result.DamageMultiplier);
        Assert.Null(result.FailureCode);
    }


    [Fact]
    public void Cut_and_thrust_can_consume_measured_contact_point_velocity()
    {
        var kinematics = new CombatContactKinematics(
            new CombatVector3(-3m, -4m, 0m), 3m);

        var cut = CombatWeaponExecutionQualityValidator.ValidateCutFromContact(
            kinematics, new CombatVector3(1m, 0m, 0m), new CombatVector3(1m, 0m, 0m));
        var thrust = CombatWeaponExecutionQualityValidator.ValidateThrustFromContact(
            kinematics, new CombatVector3(1m, 0m, 0m), new CombatVector3(1m, 0m, 0m));

        Assert.True(cut.IsValid);
        Assert.Equal(1m, cut.DamageMultiplier);
        Assert.True(thrust.IsValid);
        Assert.Equal(1m, thrust.DamageMultiplier);
    }

    [Fact]
    public void Cut_below_minimum_speed_fails_closed()
    {
        var result = CombatWeaponExecutionQualityValidator.ValidateCut(
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(1m, 0m, 0m),
            1.99m);

        Assert.False(result.IsValid);
        Assert.Equal(0m, result.DamageMultiplier);
        Assert.Equal("combat.weapon.cut_speed_below_minimum", result.FailureCode);
    }

    [Fact]
    public void Cut_rejects_missing_or_out_of_tolerance_orientation()
    {
        var missing = CombatWeaponExecutionQualityValidator.ValidateCut(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 0m), 3m);
        var outside = CombatWeaponExecutionQualityValidator.ValidateCut(
            new CombatVector3(0m, 1m, 0m), new CombatVector3(1m, 0m, 0m), 3m);

        Assert.False(missing.IsValid);
        Assert.False(outside.IsValid);
        Assert.Equal("combat.weapon.cut_orientation_out_of_tolerance", outside.FailureCode);
    }

    [Fact]
    public void Thrust_requires_eighteen_degree_alignment_and_minimum_tip_speed()
    {
        var valid = CombatWeaponExecutionQualityValidator.ValidateThrust(
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(1m, 0m, 0m),
            1.5m);
        var slow = CombatWeaponExecutionQualityValidator.ValidateThrust(
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(1m, 0m, 0m),
            1.49m);
        var misaligned = CombatWeaponExecutionQualityValidator.ValidateThrust(
            new CombatVector3(0m, 1m, 0m),
            new CombatVector3(1m, 0m, 0m),
            2m);

        Assert.True(valid.IsValid);
        Assert.Equal(1m, valid.DamageMultiplier);
        Assert.False(slow.IsValid);
        Assert.Equal("combat.weapon.thrust_speed_below_minimum", slow.FailureCode);
        Assert.False(misaligned.IsValid);
        Assert.Equal("combat.weapon.thrust_alignment_out_of_tolerance", misaligned.FailureCode);
    }
}
