using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Headless.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatantRegistrationServiceTests
{
    [Fact]
    public void Registers_player_from_authoritative_character_and_derived_statistics()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var definition = CombatantDefinition.ForPlayer(
                player,
                impactDebtCapacity: 100m,
                impactDebtDecayTimeSeconds: 2m);

            runtime.RegisterCombatant(definition);

            var context = runtime.CreateImpactContext(player.Id);
            Assert.True(context.IsSuccess);
            Assert.Equal(CombatantRole.Player, context.Value.Role);
            Assert.Equal(player.Attributes, context.Value.Attributes);
            Assert.Equal(0L, context.Value.StateRevision);
            Assert.Equal(context.Value.Resources.Vitality.CurrentBar!.Maximum,
                new DerivedStatisticsCalculator().Calculate(player.Attributes)[DerivedStatisticId.MaximumVitality].Value);
            Assert.Single(runtime.ActiveCombatants);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Registers_enemy_and_multi_bar_boss_using_content_vitality_profiles()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var attributes = new CharacterAttributes(30, 25, 20, 25, 15, 20, 20, 15);
            var enemy = new CombatantDefinition(
                EntityId.New(), CombatantRole.Enemy, attributes, 100m, 2m,
                vitalityBarMaximums: [1_200m],
                maximumPosture: 450m);
            var boss = new CombatantDefinition(
                EntityId.New(), CombatantRole.Enemy, attributes, 250m, 3m,
                vitalityBarMaximums: [8_000m, 8_000m, 8_000m],
                maximumPosture: 2_400m);

            runtime.RegisterCombatant(enemy);
            runtime.RegisterCombatant(boss);

            var enemyContext = runtime.CreateImpactContext(enemy.EntityId);
            var bossContext = runtime.CreateImpactContext(boss.EntityId);

            Assert.True(enemyContext.IsSuccess);
            Assert.True(bossContext.IsSuccess);
            Assert.Single(enemyContext.Value.Resources.Vitality.Bars);
            Assert.Equal(1_200m, enemyContext.Value.Resources.Vitality.CurrentBar!.Maximum);
            Assert.Collection(
                bossContext.Value.Resources.Vitality.Bars,
                bar => Assert.Equal(8_000m, bar.Maximum),
                bar => Assert.Equal(8_000m, bar.Maximum),
                bar => Assert.Equal(8_000m, bar.Maximum));
            Assert.Equal(2_400m, bossContext.Value.Resources.Posture.Maximum);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Restored_combatant_reattachment_preserves_current_temporal_state()
    {
        var path = CreateTemporaryPath();
        try
        {
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.MagicSwordsman,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.MagicSwordsman));
            var definition = CombatantDefinition.ForPlayer(player, 100m, 2m);
            var firstRuntime = new HeadlessCombatRuntime(path, 60m);
            firstRuntime.PlayerCharacters.Save(player);
            firstRuntime.RegisterCombatant(definition);
            firstRuntime.SetCombatantActive(player.Id, false);

            var restoredRuntime = new HeadlessCombatRuntime(path, 60m);
            restoredRuntime.AttachRestoredCombatant(definition);

            var inactive = restoredRuntime.CreateImpactContext(player.Id);
            Assert.True(inactive.IsFailure);
            Assert.Equal("combatant.not_active", inactive.Error!.Code);

            restoredRuntime.SetCombatantActive(player.Id, true);
            var attached = restoredRuntime.CreateImpactContext(player.Id);
            Assert.True(attached.IsSuccess);
            Assert.Equal(2L, attached.Value.StateRevision);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Rejects_duplicate_registration_and_unattached_context_requests()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var id = EntityId.New();
            var definition = new CombatantDefinition(
                id, CombatantRole.Enemy,
                new CharacterAttributes(10, 10, 10, 10, 10, 10, 10, 10),
                100m, 2m);

            runtime.RegisterCombatant(definition);
            Assert.Throws<InvalidOperationException>(() => runtime.RegisterCombatant(definition));

            var missing = runtime.CreateImpactContext(EntityId.New());
            Assert.True(missing.IsFailure);
            Assert.Equal("combatant.definition_not_attached", missing.Error!.Code);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Rejects_restored_state_when_authoritative_attributes_no_longer_match()
    {
        var path = CreateTemporaryPath();
        try
        {
            var id = EntityId.New();
            var player = new PlayerCharacter(
                id,
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var original = new CombatantDefinition(
                id, CombatantRole.Player, player.Attributes, 100m, 2m);
            var changed = new CombatantDefinition(
                id, CombatantRole.Player,
                new CharacterAttributes(99, 99, 99, 99, 99, 99, 99, 99),
                100m, 2m);

            var firstRuntime = new HeadlessCombatRuntime(path, 60m);
            firstRuntime.PlayerCharacters.Save(player);
            firstRuntime.RegisterCombatant(original);
            var restoredRuntime = new HeadlessCombatRuntime(path, 60m);

            var exception = Assert.Throws<InvalidOperationException>(
                () => restoredRuntime.AttachRestoredCombatant(changed));

            Assert.Contains("resource-statistics contract", exception.Message);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Updating_attached_player_definition_commits_explicit_resource_transition_atomically()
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
            runtime.RegisterCombatant(definition);

            var before = runtime.CreateImpactContext(player.Id).Value;
            var oldVitalityCurrent = before.Resources.Vitality.CurrentBar!.Current;
            var oldPostureCurrent = before.Resources.Posture.Current;

            Assert.True(player.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);
            var updatedDefinition = CombatantDefinition.ForPlayer(player, 100m, 2m);
            var contracts = new DerivedStatisticsContractFactory().Create(
                new DerivedStatisticsCalculator().Calculate(player.Attributes));
            var newProfile = new CombatantResourceFactory().Create(player.Id, contracts.Resources);
            var updatedResources = new CombatantResourceState(
                new VitalityTrack(new[]
                {
                    new ResourcePool(
                        newProfile.Vitality.CurrentBar!.Id,
                        oldVitalityCurrent,
                        newProfile.Vitality.CurrentBar.Maximum)
                }),
                new ResourcePool(
                    newProfile.Posture.Id,
                    oldPostureCurrent,
                    newProfile.Posture.Maximum));

            var update = runtime.UpdateCombatantDefinition(updatedDefinition, updatedResources);

            Assert.True(update.IsSuccess);
            Assert.Equal(before.StateRevision + 1, update.Value);
            var after = runtime.CreateImpactContext(player.Id).Value;
            Assert.Equal(player.Attributes, after.Attributes);
            Assert.Equal(oldVitalityCurrent, after.Resources.Vitality.CurrentBar!.Current);
            Assert.True(after.Resources.Vitality.CurrentBar.Maximum > before.Resources.Vitality.CurrentBar.Maximum);
            Assert.Equal(oldPostureCurrent, after.Resources.Posture.Current);
            Assert.Equal(newProfile.Posture.Maximum, after.Resources.Posture.Maximum);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    [Fact]
    public void Updating_attached_definition_rejects_implicit_resource_capacity_transition()
    {
        var path = CreateTemporaryPath();
        try
        {
            var runtime = new HeadlessCombatRuntime(path, 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            var before = runtime.CreateImpactContext(player.Id).Value;
            Assert.True(player.TryIncreaseAttribute(CharacterAttribute.Strength).IsSuccess);
            var updatedDefinition = CombatantDefinition.ForPlayer(player, 100m, 2m);

            var update = runtime.UpdateCombatantDefinition(updatedDefinition, before.Resources);

            Assert.True(update.IsFailure);
            Assert.Equal("combatant.resource_transition_mismatch", update.Error!.Code);
            var after = runtime.CreateImpactContext(player.Id).Value;
            Assert.Equal(before.StateRevision, after.StateRevision);
            Assert.Equal(before.Attributes, after.Attributes);
            Assert.Equal(before.Resources, after.Resources);
        }
        finally
        {
            DeleteTemporaryDirectory(path);
        }
    }

    private static string CreateTemporaryPath() =>
        Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "combat-temporal.json");

    private static void DeleteTemporaryDirectory(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }
}
