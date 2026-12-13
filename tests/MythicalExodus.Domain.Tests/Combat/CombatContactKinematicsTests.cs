using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatContactKinematicsTests
{
    [Fact]
    public void Closing_speed_uses_relative_velocity_along_contact_normal()
    {
        var manifold = new CombatContactManifold(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 0m), 0.1m, 0.9m);

        var result = CombatContactKinematicsCalculator.Calculate(
            manifold,
            new CombatVector3(3m, 0m, 0m),
            CombatVector3.Zero);

        Assert.Equal(new CombatVector3(-3m, 0m, 0m), result.RelativeVelocity);
        Assert.Equal(3m, result.ClosingSpeedMetersPerSecond);
    }

    [Fact]
    public void Separating_motion_has_no_closing_speed()
    {
        var manifold = new CombatContactManifold(
            CombatVector3.Zero, new CombatVector3(1m, 0m, 0m), 0m, 1m);

        var result = CombatContactKinematicsCalculator.Calculate(
            manifold,
            CombatVector3.Zero,
            new CombatVector3(2m, 0m, 0m));

        Assert.Equal(0m, result.ClosingSpeedMetersPerSecond);
    }

    [Fact]
    public void Undefined_geometric_normal_does_not_invent_a_closing_direction()
    {
        var manifold = new CombatContactManifold(CombatVector3.Zero, null, 0.5m, 0m);

        var result = CombatContactKinematicsCalculator.Calculate(
            manifold, new CombatVector3(1m, 0m, 0m), CombatVector3.Zero);

        Assert.Equal(0m, result.ClosingSpeedMetersPerSecond);
        Assert.Equal(new CombatVector3(-1m, 0m, 0m), result.RelativeVelocity);
    }
}
