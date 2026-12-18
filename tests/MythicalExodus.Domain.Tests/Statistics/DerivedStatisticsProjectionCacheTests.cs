using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Application.Statistics;

namespace MythicalExodus.Domain.Tests.Statistics;

public sealed class DerivedStatisticsProjectionCacheTests
{
    [Fact]
    public void StrengthUpdate_RecalculatesOnlyDirectAndTransitiveDependents()
    {
        var entityId = EntityId.New();
        var initial = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var updated = initial.Increase(CharacterAttribute.Strength);
        var cache = new DerivedStatisticsProjectionCache();

        var registered = cache.Register(entityId, initial);
        var result = cache.Update(entityId, updated);
        var expected = new DerivedStatisticsCalculator().Calculate(updated);

        Assert.Equal(0L, registered.Revision);
        Assert.Equal(1L, result.Revision);
        Assert.Contains(DerivedStatisticId.MaximumVitality, result.RecalculatedStatistics);
        Assert.Contains(DerivedStatisticId.MaximumAura, result.RecalculatedStatistics);
        Assert.Contains(DerivedStatisticId.MaximumNaturalEnergy, result.RecalculatedStatistics);
        Assert.Contains(DerivedStatisticId.MaximumAbyssalEnergy, result.RecalculatedStatistics);
        Assert.DoesNotContain(DerivedStatisticId.MaximumMana, result.RecalculatedStatistics);
        Assert.DoesNotContain(DerivedStatisticId.MaximumAstralPower, result.RecalculatedStatistics);

        foreach (var statistic in Enum.GetValues<DerivedStatisticId>())
        {
            var expectedValue = expected[statistic];
            var actualValue = result.Snapshot[statistic];
            Assert.Equal(expectedValue.Unit, actualValue.Unit);
            Assert.Equal(expectedValue.BaseValue, actualValue.BaseValue);
            Assert.Equal(expectedValue.Value, actualValue.Value);
            Assert.Equal(expectedValue.Contributions, actualValue.Contributions);
        }
    }

    [Fact]
    public void UnchangedAttributes_DoNotAdvanceRevisionOrRecalculate()
    {
        var entityId = EntityId.New();
        var attributes = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var cache = new DerivedStatisticsProjectionCache();
        cache.Register(entityId, attributes);

        var result = cache.Update(entityId, attributes);

        Assert.Equal(0L, result.Revision);
        Assert.Empty(result.RecalculatedStatistics);
    }

    [Fact]
    public void GetOrUpdate_CreatesMissingProjectionAndThenReusesIt()
    {
        var entityId = EntityId.New();
        var attributes = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var cache = new DerivedStatisticsProjectionCache();

        var created = cache.GetOrUpdate(entityId, attributes);
        var reused = cache.GetOrUpdate(entityId, attributes);

        Assert.Equal(Enum.GetValues<DerivedStatisticId>().Length, created.RecalculatedStatistics.Count);
        Assert.Equal(0L, reused.Revision);
        Assert.Empty(reused.RecalculatedStatistics);
    }

    [Fact]
    public void Preview_DoesNotMutateRegisteredProjection()
    {
        var entityId = EntityId.New();
        var initial = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var updated = initial.Increase(CharacterAttribute.Strength);
        var cache = new DerivedStatisticsProjectionCache();
        cache.Register(entityId, initial);

        var preview = cache.Preview(updated);
        var current = cache.Get(entityId);
        var expected = new DerivedStatisticsCalculator().Calculate(updated);

        Assert.Equal(0L, current.Revision);
        Assert.Equal(initial, cache.GetOrUpdate(entityId, initial).Snapshot.Attributes);
        foreach (var statistic in Enum.GetValues<DerivedStatisticId>())
            Assert.Equal(expected[statistic].Value, preview[statistic].Value);
        Assert.Equal(new DerivedStatisticsCalculator().Calculate(initial)[DerivedStatisticId.MaximumVitality].Value,
            current.Snapshot[DerivedStatisticId.MaximumVitality].Value);
    }

    [Fact]
    public void Update_RejectsUnknownEntity()
    {
        var cache = new DerivedStatisticsProjectionCache();

        Assert.Throws<KeyNotFoundException>(() =>
            cache.Update(EntityId.New(), new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20)));
    }

    [Fact]
    public void CalculateSelected_ReturnsOnlyRequestedOutputsWhileCalculatingTheirPrerequisites()
    {
        var attributes = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);
        var calculator = new DerivedStatisticsCalculator();
        var full = calculator.Calculate(attributes);

        var selected = calculator.CalculateSelected(
            attributes,
            [DerivedStatisticId.MaximumNaturalEnergy, DerivedStatisticId.JumpHeight]);

        Assert.Equal(2, selected.Count);
        Assert.Equal(full[DerivedStatisticId.MaximumNaturalEnergy].Value,
            selected[DerivedStatisticId.MaximumNaturalEnergy].Value);
        Assert.Equal(full[DerivedStatisticId.JumpHeight].Value,
            selected[DerivedStatisticId.JumpHeight].Value);
        Assert.DoesNotContain(DerivedStatisticId.MaximumAura, selected.Keys);
        Assert.DoesNotContain(DerivedStatisticId.JumpSpeed, selected.Keys);
    }

    [Fact]
    public void CalculateSelected_EachStatisticMatchesTheCompleteSnapshot()
    {
        var attributes = new CharacterAttributes(17, 28, 39, 44, 51, 63, 72, 88);
        var calculator = new DerivedStatisticsCalculator();
        var complete = calculator.Calculate(attributes);

        foreach (var statistic in Enum.GetValues<DerivedStatisticId>())
        {
            var selected = calculator.CalculateSelected(attributes, [statistic]);

            Assert.Single(selected);
            Assert.Equal(complete[statistic].Value, selected[statistic].Value);
            Assert.Equal(complete[statistic].Unit, selected[statistic].Unit);
        }
    }

    [Fact]
    public void CalculateSelected_RejectsUnknownStatisticIdentifiers()
    {
        var attributes = new CharacterAttributes(20, 20, 20, 20, 20, 20, 20, 20);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DerivedStatisticsCalculator().CalculateSelected(attributes, [(DerivedStatisticId)999]));
    }
}
