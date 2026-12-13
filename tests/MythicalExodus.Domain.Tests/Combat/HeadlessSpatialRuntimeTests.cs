using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Headless.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class HeadlessSpatialRuntimeTests
{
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
