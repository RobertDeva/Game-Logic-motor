using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Statistics;

public sealed class StatModifierSetTests
{
    [Fact]
    public void SetStoresModifierDescriptionsInStableIdentityOrderWithoutEvaluatingThem()
    {
        var firstId = new EntityId(Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var secondId = new EntityId(Guid.Parse("00000000-0000-0000-0000-000000000002"));
        var source = EntityId.New();
        var first = new StatModifier(
            secondId,
            source,
            new StatId("MaximumVitality"),
            StatModifierOperation.Flat,
            100m);
        var second = new StatModifier(
            firstId,
            source,
            new StatId("PhysicalDefense"),
            StatModifierOperation.AdditivePercentage,
            0.1m);

        var set = new StatModifierSet([first, second]);

        Assert.Equal(new[] { firstId, secondId }, set.Modifiers.Select(modifier => modifier.Id));
        Assert.Equal(StatModifierOperation.AdditivePercentage, set.Modifiers[0].Operation);
        Assert.Equal(0.1m, set.Modifiers[0].Value);
        Assert.Equal(StatModifierOperation.Flat, set.Modifiers[1].Operation);
        Assert.Equal(100m, set.Modifiers[1].Value);
    }

    [Fact]
    public void SetRejectsDuplicateModifierIdentities()
    {
        var id = EntityId.New();
        var source = EntityId.New();
        var first = new StatModifier(id, source, new StatId("MaximumVitality"), StatModifierOperation.Flat, 10m);
        var second = new StatModifier(id, source, new StatId("PhysicalDefense"), StatModifierOperation.Override, 20m);

        Assert.Throws<ArgumentException>(() => new StatModifierSet([first, second]));
    }

    [Fact]
    public void EmptySetIsSharedAndContainsNoModifierDescriptions()
    {
        Assert.Same(StatModifierSet.Empty, StatModifierSet.Empty);
        Assert.Empty(StatModifierSet.Empty.Modifiers);
    }
}
