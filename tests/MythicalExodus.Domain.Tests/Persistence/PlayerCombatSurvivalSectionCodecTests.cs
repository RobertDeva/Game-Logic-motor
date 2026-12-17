using System.Text.Json;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class PlayerCombatSurvivalSectionCodecTests
{
    [Fact]
    public async Task RoundTrip_PreservesVitalityOrderAndPostureExactly()
    {
        var playerId = EntityId.New();
        var state = CreateState(playerId);
        var repository = new TestRepository([state]);
        var exporter = PlayerCombatSurvivalSectionCodec.CreateExporter(repository);
        var payload = await exporter.ExportAsync();
        var section = new SaveSectionData(
            PlayerCombatSurvivalSectionCodec.SectionId,
            PlayerCombatSurvivalSectionCodec.CurrentSchemaVersion,
            payload);

        var restored = Assert.Single(PlayerCombatSurvivalSectionCodec.Read(section));

        Assert.Equal(playerId, restored.PlayerId);
        Assert.Equal(7, restored.Revision);
        Assert.Equal(new[] { "vitality-a", "vitality-b" },
            restored.Resources.Vitality.Bars.Select(bar => bar.Id.Value));
        Assert.Equal(new[] { 35m, 100m },
            restored.Resources.Vitality.Bars.Select(bar => bar.Current));
        Assert.Equal(25m, restored.Resources.Posture.Current);
        Assert.Equal(100m, restored.Resources.Posture.Maximum);
    }

    [Fact]
    public void Read_RejectsUnsupportedSchemaVersion()
    {
        using var payload = JsonDocument.Parse("[]");
        var section = new SaveSectionData(PlayerCombatSurvivalSectionCodec.SectionId, 2, payload.RootElement);

        Assert.Throws<InvalidDataException>(() => PlayerCombatSurvivalSectionCodec.Read(section));
    }

    [Fact]
    public void Read_RejectsDuplicatePlayerRecords()
    {
        var id = Guid.NewGuid();
        var json = "[{\"PlayerId\":\"" + id + "\",\"Revision\":0,\"VitalityBars\":[],\"Posture\":{\"Id\":\"posture\",\"Current\":0,\"Maximum\":100}},{\"PlayerId\":\"" + id + "\",\"Revision\":0,\"VitalityBars\":[],\"Posture\":{\"Id\":\"posture-2\",\"Current\":0,\"Maximum\":100}}]";
        using var payload = JsonDocument.Parse(json);
        var section = new SaveSectionData(
            PlayerCombatSurvivalSectionCodec.SectionId,
            PlayerCombatSurvivalSectionCodec.CurrentSchemaVersion,
            payload.RootElement);

        Assert.Throws<InvalidDataException>(() => PlayerCombatSurvivalSectionCodec.Read(section));
    }

    [Fact]
    public void Read_RejectsMalformedVitalityTrack()
    {
        var id = Guid.NewGuid();
        var json = "[{\"PlayerId\":\"" + id + "\",\"Revision\":0,\"VitalityBars\":[{\"Id\":\"v1\",\"Current\":80,\"Maximum\":100},{\"Id\":\"v2\",\"Current\":90,\"Maximum\":100}],\"Posture\":{\"Id\":\"posture\",\"Current\":0,\"Maximum\":100}}]";
        using var payload = JsonDocument.Parse(json);
        var section = new SaveSectionData(
            PlayerCombatSurvivalSectionCodec.SectionId,
            PlayerCombatSurvivalSectionCodec.CurrentSchemaVersion,
            payload.RootElement);

        Assert.Throws<InvalidDataException>(() => PlayerCombatSurvivalSectionCodec.Read(section));
    }

    private static PlayerCombatSurvivalState CreateState(EntityId playerId) =>
        new(playerId,
            new CombatantResourceState(
                new VitalityTrack([
                    new ResourcePool(new ResourceId("vitality-a"), 35m, 100m),
                    new ResourcePool(new ResourceId("vitality-b"), 100m, 100m)
                ]),
                new ResourcePool(new ResourceId("posture"), 25m, 100m)),
            7);

    private sealed class TestRepository(IReadOnlyList<PlayerCombatSurvivalState> states)
        : IPlayerCombatSurvivalStateRepository
    {
        public void SaveCombatSurvivalState(PlayerCombatSurvivalState state) => throw new NotSupportedException();
        public PlayerCombatSurvivalState? LoadCombatSurvivalState(EntityId playerId) => states.SingleOrDefault(x => x.PlayerId == playerId);
        public IReadOnlyList<PlayerCombatSurvivalState> LoadAllCombatSurvivalStates() => states;
        public bool DeleteCombatSurvivalState(EntityId playerId) => throw new NotSupportedException();
    }
}
