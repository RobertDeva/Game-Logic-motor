using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Economy;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Headless.Combat;

namespace MythicalExodus.Domain.Tests.Architecture;

public sealed class CombatantRegistrationOwnershipTests
{
    [Fact]
    public void ProgressionTransaction_RejectsChangingPermanentClass()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
            runtime.SoulWallets.SaveWallet(SoulWallet.Create(player.Id, 100));
            runtime.RegisterCombatant(definition);
            var expectedWallet = runtime.SoulWallets.LoadWallet(player.Id)!;
            var resources = runtime.CreateImpactContext(player.Id).Value.Resources;

            var changedClass = PlayerCharacter.Restore(
                player.Id,
                PlayerClass.MagicSwordsman,
                player.InitialAttributes,
                player.Attributes);
            var changedDefinition = CombatantDefinition.ForPlayer(changedClass, 100m, 2m);

            var result = runtime.PurchaseAttributePoint(
                player,
                changedClass,
                expectedWallet,
                1,
                changedDefinition,
                resources);

            Assert.True(result.IsFailure);
            Assert.Equal("character.progression.immutable_state_changed", result.Error!.Code);
            Assert.Equal(0L, runtime.CreateImpactContext(player.Id).Value.StateRevision);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void ProgressionTransaction_RejectsChangingCharacterLifecycle()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
            runtime.SoulWallets.SaveWallet(SoulWallet.Create(player.Id, 100));
            runtime.RegisterCombatant(definition);
            var expectedWallet = runtime.SoulWallets.LoadWallet(player.Id)!;
            var resources = runtime.CreateImpactContext(player.Id).Value.Resources;

            var retiredPlayer = PlayerCharacter.Restore(
                player.Id,
                player.Class,
                player.InitialAttributes,
                player.Attributes,
                isActive: false);

            var result = runtime.PurchaseAttributePoint(
                player,
                retiredPlayer,
                expectedWallet,
                1,
                definition,
                resources);

            Assert.True(result.IsFailure);
            Assert.Equal("character.progression.immutable_state_changed", result.Error!.Code);
            Assert.Equal(0L, runtime.CreateImpactContext(player.Id).Value.StateRevision);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    private static string CreateTemporaryPath() =>
        Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "game-save.json");

    private static void DeleteTemporaryDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
