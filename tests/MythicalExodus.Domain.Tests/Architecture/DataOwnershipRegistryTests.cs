using MythicalExodus.Application.Architecture;

namespace MythicalExodus.Domain.Tests.Architecture;

public sealed class DataOwnershipRegistryTests
{
    [Fact]
    public void CurrentCatalog_DeclaresOneOwnerForEachExistingAuthoritativeStateArea()
    {
        var registry = CurrentDataOwnershipCatalog.Create();

        Assert.Equal(7, registry.Definitions.Count);
        Assert.Equal(new DataOwnerId("PlayerCharacter"),
            registry.GetOwner(new AuthoritativeDataKey("character.attributes")));
        Assert.Equal(new DataOwnerId("ICombatTemporalStateStore"),
            registry.GetOwner(new AuthoritativeDataKey("combat.vitality")));
    }

    [Fact]
    public void DuplicateDataKey_IsRejectedEvenWhenOwnersMatch()
    {
        var key = new AuthoritativeDataKey("character.attributes");
        var owner = new DataOwnerId("PlayerCharacter");

        Assert.Throws<ArgumentException>(() => new DataOwnershipRegistry([
            new(key, owner, "First declaration."),
            new(key, owner, "Duplicate declaration.")
        ]));
    }

    [Fact]
    public void UnknownDataKey_DoesNotAcquireAnImplicitOwner()
    {
        var registry = CurrentDataOwnershipCatalog.Create();

        Assert.False(registry.TryGetOwner(new AuthoritativeDataKey("equipment.loadout"), out _));
        Assert.Throws<KeyNotFoundException>(() =>
            registry.GetOwner(new AuthoritativeDataKey("equipment.loadout")));
    }
}
