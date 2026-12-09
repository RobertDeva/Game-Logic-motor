using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class PlayerCombatResourceFactoryTests
{
    [Fact]
    public void Factory_initializes_player_vitality_and_posture_from_derived_statistics()
    {
        var attributes = new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99);
        var statistics = new DerivedStatisticsCalculator().Calculate(attributes);
        var resourceContract = new DerivedStatisticsContractFactory().Create(statistics).Resources;

        var state = new PlayerCombatResourceFactory().Create(
            resourceContract,
            new ResourceId("player-vitality"),
            new ResourceId("player-posture"));

        Assert.Single(state.Vitality.Bars);
        Assert.Equal(5000m, state.Vitality.CurrentBar!.Maximum);
        Assert.Equal(5000m, state.Vitality.CurrentBar.Current);
        Assert.Equal(275m, state.Posture.Maximum);
        Assert.Equal(275m, state.Posture.Current);
    }

    [Fact]
    public void Factory_uses_the_actual_attribute_profile_instead_of_fixed_resource_values()
    {
        var attributes = new CharacterAttributes(1, 1, 1, 1, 1, 1, 1, 1);
        var statistics = new DerivedStatisticsCalculator().Calculate(attributes);
        var resourceContract = new DerivedStatisticsContractFactory().Create(statistics).Resources;

        var state = new PlayerCombatResourceFactory().Create(
            resourceContract,
            new ResourceId("player-vitality"),
            new ResourceId("player-posture"));

        Assert.Equal(statistics.Get(DerivedStatisticId.MaximumVitality), state.Vitality.CurrentBar!.Maximum);
        Assert.Equal(statistics.Get(DerivedStatisticId.MaximumPosture), state.Posture.Maximum);
        Assert.NotEqual(5000m, state.Vitality.CurrentBar.Maximum);
    }

    [Fact]
    public void Factory_rejects_null_statistics()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new PlayerCombatResourceFactory().Create(
                null!,
                new ResourceId("vitality"),
                new ResourceId("posture")));
    }
}
