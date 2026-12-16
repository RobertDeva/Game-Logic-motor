using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class CombatantSaveSectionCodecTests
{
    [Fact]
    public async Task ExportAndRead_RoundTripsAuthoritativeCombatantProgressionWithoutRuntimeState()
    {
        var store = new InMemoryCombatTemporalStateStore();
        var state = CreateState();
        store.Register(state);
        store.SetActive(state.EntityId, false, SimulationInstant.Zero);

        var exporter = CombatantSaveSectionCodec.CreateExporter(store);
        var payload = await exporter.ExportAsync();
        var section = new SaveSectionData(exporter.SectionId, exporter.SchemaVersion, payload);

        var restored = Assert.Single(CombatantSaveSectionCodec.Read(section));

        Assert.Equal(state, restored.State);
        Assert.False(restored.IsActive);
        Assert.Equal("combatant.temporal", section.SectionId);
        Assert.Equal(1, section.SchemaVersion);
    }

    [Fact]
    public void Read_RejectsUnsupportedSchemaVersion()
    {
        using var document = System.Text.Json.JsonDocument.Parse("[]");
        var section = new SaveSectionData(CombatantSaveSectionCodec.SectionId, 99, document.RootElement);

        Assert.Throws<InvalidDataException>(() => CombatantSaveSectionCodec.Read(section));
    }

    [Fact]
    public void Read_RejectsDuplicateCombatantIdentity()
    {
        using var document = System.Text.Json.JsonDocument.Parse(
            """[{"entityId":"11111111-1111-1111-1111-111111111111"},{"entityId":"11111111-1111-1111-1111-111111111111"}]""");
        var section = new SaveSectionData(
            CombatantSaveSectionCodec.SectionId,
            CombatantSaveSectionCodec.CurrentSchemaVersion,
            document.RootElement);

        Assert.Throws<InvalidDataException>(() => CombatantSaveSectionCodec.Read(section));
    }

    private static CombatTemporalState CreateState()
    {
        var attributes = new CharacterAttributes(40, 40, 40, 40, 40, 40, 40, 40);
        var snapshot = new DerivedStatisticsCalculator().Calculate(attributes);
        var statistics = new DerivedStatisticsContractFactory().Create(snapshot).Resources;
        var resources = new CombatantResourceState(
            new VitalityTrack([new ResourcePool(new ResourceId("vitality"), 850m, 1_000m)]),
            new ResourcePool(new ResourceId("posture"), 120m, 250m));

        return new CombatTemporalState(
            EntityId.New(),
            resources,
            statistics,
            impactDebt: 0.35m,
            debtCapacity: 100m,
            debtDecayTimeSeconds: 2m,
            lastProcessedAt: new SimulationInstant(42),
            pressureReceivedSinceLastUpdate: true,
            revision: 7);
    }
}
