using System.Reflection;
using MythicalExodus.Application.Architecture;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Domain.Tests.Architecture;

public sealed class DataOwnershipRegistryTests
{
    [Fact]
    public void CurrentCatalog_DeclaresOneOwnerForEachExistingAuthoritativeStateArea()
    {
        var registry = CurrentDataOwnershipCatalog.Create();

        Assert.Equal(11, registry.Definitions.Count);
        Assert.Equal(new DataOwnerId("PlayerCharacter"),
            registry.GetOwner(new AuthoritativeDataKey("character.attributes")));
        Assert.Equal(new DataOwnerId("ICombatTemporalStateStore"),
            registry.GetOwner(new AuthoritativeDataKey("combat.vitality")));
        Assert.Equal(new DataOwnerId("SoulWallet"),
            registry.GetOwner(new AuthoritativeDataKey("economy.souls")));
        Assert.Equal(new DataOwnerId("PlayerEnergyState"),
            registry.GetOwner(new AuthoritativeDataKey("player.energy")));
    }

    [Fact]
    public void OwnershipGuard_AcceptsOnlyTheDeclaredOwner()
    {
        var guard = CurrentDataOwnershipCatalog.CreateGuard();
        var key = new AuthoritativeDataKey("combat.vitality");
        var owner = new DataOwnerId("ICombatTemporalStateStore");

        guard.EnsureOwner(key, owner);

        Assert.Throws<InvalidOperationException>(() =>
            guard.EnsureOwner(key, new DataOwnerId("CombatantRegistrationService")));
        Assert.Throws<KeyNotFoundException>(() =>
            guard.EnsureOwner(new AuthoritativeDataKey("equipment.loadout"), owner));
    }

    [Fact]
    public void AuthoritativeDomainObjects_DoNotExposePublicPropertySetters()
    {
        Assert.Null(typeof(PlayerCharacter).GetProperty(nameof(PlayerCharacter.Class))!.GetSetMethod());
        Assert.Null(typeof(PlayerCharacter).GetProperty(nameof(PlayerCharacter.InitialAttributes))!.GetSetMethod());
        Assert.Null(typeof(PlayerCharacter).GetProperty(nameof(PlayerCharacter.Attributes))!.GetSetMethod());

        foreach (var property in typeof(CombatTemporalState).GetProperties(BindingFlags.Instance | BindingFlags.Public))
            Assert.Null(property.GetSetMethod());

        foreach (var property in typeof(CombatantDefinition).GetProperties(BindingFlags.Instance | BindingFlags.Public))
            Assert.Null(property.GetSetMethod());
    }

    [Fact]
    public void CombatantRegistrationService_RejectsAnInconsistentOwnershipCatalog()
    {
        var definitions = CurrentDataOwnershipCatalog.Create().Definitions
            .Select(definition => definition.DataKey.Value == "combat.vitality"
                ? new DataOwnershipDefinition(
                    definition.DataKey,
                    new DataOwnerId("CombatantRegistrationService"),
                    definition.Description)
                : new DataOwnershipDefinition(
                    definition.DataKey,
                    definition.Owner,
                    definition.Description));
        var guard = new DataOwnershipGuard(new DataOwnershipRegistry(definitions));

        Assert.Throws<InvalidOperationException>(() =>
            new CombatantRegistrationService(
                new InMemoryCombatTemporalStateStore(),
                () => SimulationInstant.Zero,
                ownershipGuard: guard));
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
