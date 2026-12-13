using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Headless.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class HeadlessCombatInputIntegrationTests
{
    [Fact]
    public void Headless_runtime_exposes_input_router_connected_to_its_action_scheduler()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var savePath = Path.Combine(directory, "combat.json");

        try
        {
            var runtime = new HeadlessCombatRuntime(savePath, ticksPerSecond: 60m);
            var player = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(player, 100m, 2m));

            var timeline = new CombatActionTimelineDefinition(
                new ActionId("player.test-attack"),
                durationTicks: 10,
                recoveryTicks: 2,
                activeWindows: [new CombatActionTickWindow(2, 8)],
                activePhaseStartsAtTick: 2);

            var receipt = runtime.ActionInputs.Submit(
                new CombatActionRequest(timeline.ActionId, player.Id),
                CombatScheduledActionKind.Offensive,
                timeline);

            Assert.Equal(CombatActionScheduleStatus.Started, receipt.Status);
            Assert.Equal(receipt.ActionInstanceId,
                Assert.Single(runtime.Actions.GetActiveActions(player.Id)).ActionInstanceId);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
