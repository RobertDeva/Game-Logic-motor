using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Statistics;

public sealed class DerivedStatisticsModifierComposerTests
{
    [Fact]
    public void Compose_AppliesModifiersInExplicitDeterministicOrderWithoutMutatingBaseSnapshot()
    {
        var attributes = new CharacterAttributes(10, 11, 12, 13, 14, 15, 16, 17);
        var baseSnapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var baseValue = baseSnapshot.Get(DerivedStatisticId.MaximumVitality);
        var modifiers = new StatModifierSet([
            new StatModifier(
                new ContentId("modifier.multiply"),
                new ContentId("equipment.armor"),
                DerivedStatisticId.MaximumVitality,
                StatModifierOperation.Multiply,
                2m,
                order: 30),
            new StatModifier(
                new ContentId("modifier.flat"),
                new ContentId("equipment.armor"),
                DerivedStatisticId.MaximumVitality,
                StatModifierOperation.AddFlat,
                50m,
                order: 10),
            new StatModifier(
                new ContentId("modifier.percent"),
                new ContentId("effect.blessing"),
                DerivedStatisticId.MaximumVitality,
                StatModifierOperation.AddPercentage,
                0.10m,
                order: 20)
        ]);

        var modified = new DerivedStatisticsModifierComposer().Compose(baseSnapshot, modifiers);

        Assert.Same(baseSnapshot, modified.BaseSnapshot);
        Assert.Equal(baseValue, baseSnapshot.Get(DerivedStatisticId.MaximumVitality));
        Assert.Equal((baseValue + 50m) * 1.10m * 2m,
            modified.Get(DerivedStatisticId.MaximumVitality));
        Assert.Equal(
            new[] { "modifier.flat", "modifier.percent", "modifier.multiply" },
            modified[DerivedStatisticId.MaximumVitality].Applications.Select(item => item.ModifierId.Value));
        Assert.Equal(3, modified[DerivedStatisticId.MaximumVitality].Applications.Count);
    }

    [Fact]
    public void Compose_OverrideUsesItsExplicitOrderAndUnmodifiedStatisticsRemainEqual()
    {
        var baseSnapshot = new DerivedStatisticsCalculator().Calculate(
            new CharacterAttributes(10, 11, 12, 13, 14, 15, 16, 17));
        var modifiers = new StatModifierSet([
            new StatModifier(
                new ContentId("modifier.override"),
                new ContentId("effect.transformation"),
                DerivedStatisticId.MaximumVitality,
                StatModifierOperation.Override,
                999m,
                order: 100)
        ]);

        var modified = new DerivedStatisticsModifierComposer().Compose(baseSnapshot, modifiers);

        Assert.Equal(999m, modified.Get(DerivedStatisticId.MaximumVitality));
        Assert.Equal(baseSnapshot.Get(DerivedStatisticId.PhysicalDefense),
            modified.Get(DerivedStatisticId.PhysicalDefense));
        Assert.Empty(modified[DerivedStatisticId.PhysicalDefense].Applications);
    }

    [Fact]
    public void ModifierSet_RejectsDuplicateIdsAndUnknownTargets()
    {
        var id = new ContentId("modifier.duplicate");
        var first = new StatModifier(id, new ContentId("item.sword"),
            DerivedStatisticId.PhysicalDefense, StatModifierOperation.AddFlat, 1m, 0);
        var second = new StatModifier(id, new ContentId("item.shield"),
            DerivedStatisticId.PhysicalDefense, StatModifierOperation.AddFlat, 2m, 1);

        Assert.Throws<ArgumentException>(() => new StatModifierSet([first, second]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StatModifier(
            new ContentId("modifier.unknown"),
            new ContentId("item.sword"),
            (DerivedStatisticId)999,
            StatModifierOperation.AddFlat,
            1m,
            0));
    }
}
