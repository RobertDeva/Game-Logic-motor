using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Headless.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class HeadlessSpatialRuntimeTests
{

    [Fact]
    public void Runtime_routes_named_weapon_contact_into_the_resolved_impact()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"mythical-named-contact-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var runtime = new HeadlessCombatRuntime(Path.Combine(directory, "save.json"), 60m);
            var attacker = new PlayerCharacter(
                EntityId.New(), PlayerClass.Warrior, PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var defender = new PlayerCharacter(
                EntityId.New(), PlayerClass.Warrior, PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(attacker);
            runtime.PlayerCharacters.Save(defender);
            var bodyMap = new CombatBodyCollisionMap([
                new CombatBodyCollisionZone("torso", new CombatLocalSphere(CombatVector3.Zero, 0.1m))
            ]);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(attacker, 100m, 2m));
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(defender, 100m, 2m, bodyCollisionMap: bodyMap));
            runtime.Spatial.SetState(new CombatantSpatialState(
                attacker.Id, CombatVector3.Zero, CombatFacing.Forward, CombatVector3.Zero));
            runtime.Spatial.SetState(new CombatantSpatialState(
                defender.Id, new CombatVector3(0m, 0m, 0.5m), CombatFacing.Forward, CombatVector3.Zero));

            var timeline = new CombatActionTimelineDefinition(
                new MythicalExodus.Domain.Actions.ActionId("runtime.named-zone-attack"),
                4, 1, [new CombatActionTickWindow(1, 3)], activePhaseStartsAtTick: 1);
            var action = runtime.Actions.Schedule(attacker.Id, CombatScheduledActionKind.Offensive, timeline);
            var weapon = new CombatWeaponCollisionProfile([
                new CombatWeaponCollisionPart("blade",
                    new CombatLocalSphere(new CombatVector3(0m, 0m, 0.5m), 0.1m))
            ], 4, 0.08m);
            var pose = new CombatWeaponPose(
                CombatVector3.Zero,
                new CombatVector3(1m, 0m, 0m),
                new CombatVector3(0m, 1m, 0m),
                new CombatVector3(0m, 0m, 1m));
            var poseTrack = new CombatWeaponPoseTrack(timeline.ActionId, [
                new CombatWeaponPoseKeyframe(1, pose),
                new CombatWeaponPoseKeyframe(2, pose)
            ]);
            var physical = new DamageTypeId("physical");
            var impact = new CombatImpactResolutionRequest(
                runtime.CreateImpactContext(attacker.Id).Value,
                runtime.CreateImpactContext(defender.Id).Value,
                CombatActionCategory.PlayerNormalAttack,
                [new CombatAttackDamageComponent(
                    physical, new OffensiveDamageComponentDefinition("blade", 100m, []), isPhysical: true)],
                new Dictionary<DamageTypeId, DamageResistanceProfile>
                {
                    [physical] = new DamageResistanceProfile(physical, 0m, 0m, 0m, 0m, 0m, 0.60m, 1m)
                },
                new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
                CombatDefenseResponse.None,
                false,
                0m,
                new ImpactResonanceParameters(100m, 100m, 100m, 100m));

            var step = runtime.AdvanceAndProcessWeaponGeometryScheduled(
                SimulationDuration.FromTicks(2),
                [new ScheduledCombatWeaponImpactRequest(
                    action.ActionInstanceId, impact, weapon, poseTrack, new CombatCollisionProfile([]),
                    executionQuality: CombatWeaponExecutionQualityValidator.ValidateCut(
                        new CombatVector3(1m, 0m, 0m), new CombatVector3(1m, 0m, 0m), 3m))]);

            Assert.True(step.IsSuccess);
            var resolved = Assert.Single(step.Value.ImpactBatch);
            var contact = Assert.Single(resolved.Contacts);
            Assert.Equal("blade", contact.WeaponPartId);
            Assert.Equal("torso", contact.DefenderZoneId);
            Assert.Equal(CombatVector3.Zero, contact.RelativeVelocity);
            Assert.Equal(0m, contact.ClosingSpeedMetersPerSecond);
            Assert.Equal(0m, contact.TimeFraction);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Runtime_advances_root_motion_on_each_shared_logical_tick()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"mythical-spatial-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var runtime = new HeadlessCombatRuntime(Path.Combine(directory, "save.json"), 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.PlayerCharacters.Save(player);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));
            runtime.Spatial.SetState(new CombatantSpatialState(
                player.Id,
                CombatVector3.Zero,
                new CombatFacing(1m, 0m),
                CombatVector3.Zero));

            var rootMotion = new CombatRootMotionProfile([
                new CombatRootMotionKeyframe(0, CombatVector3.Zero),
                new CombatRootMotionKeyframe(2, new CombatVector3(0m, 0m, 2m))
            ]);
            runtime.Actions.Schedule(
                player.Id,
                CombatScheduledActionKind.Offensive,
                new CombatActionTimelineDefinition(
                    new MythicalExodus.Domain.Actions.ActionId("runtime.root-motion"),
                    2,
                    0,
                    [],
                    activePhaseStartsAtTick: 0,
                    rootMotion: rootMotion));

            var step = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(2),
                Array.Empty<CombatImpactResolutionRequest>());

            Assert.True(step.IsSuccess);
            Assert.Equal(2L, runtime.Now.Tick);
            Assert.Equal(runtime.Now.Tick, runtime.Spatial.CurrentTick);
            Assert.Equal(new CombatVector3(2m, 0m, 0m), runtime.Spatial.GetState(player.Id).Position);
            Assert.Equal(new CombatVector3(1m, 0m, 0m), runtime.Spatial.GetState(player.Id).VelocityPerTick);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
