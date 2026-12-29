using System.Text.Json;
using System.Text.Json.Nodes;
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

        var exporter = CombatantSaveSectionCodec.CreateExporter(store);
        var payload = await exporter.ExportAsync();
        var section = new SaveSectionData(exporter.SectionId, exporter.SchemaVersion, payload);

        var restored = Assert.Single(CombatantSaveSectionCodec.Read(section));

        Assert.Equal(state.EntityId, restored.State.EntityId);
        Assert.Equal(state.Resources.Vitality.Bars[0].Current, restored.State.Resources.Vitality.Bars[0].Current);
        Assert.Equal(state.Resources.Posture.Current, restored.State.Resources.Posture.Current);
        Assert.Equal(state.ImpactDebt, restored.State.ImpactDebt);
        Assert.Equal(state.DebtCapacity, restored.State.DebtCapacity);
        Assert.Equal(state.DebtDecayTimeSeconds, restored.State.DebtDecayTimeSeconds);
        Assert.Equal(state.LastProcessedAt, restored.State.LastProcessedAt);
        Assert.Equal(state.PressureReceivedSinceLastUpdate, restored.State.PressureReceivedSinceLastUpdate);
        Assert.Equal(state.Revision, restored.State.Revision);
        Assert.Equal(state.ResourceStatistics.MaximumVitality, restored.State.ResourceStatistics.MaximumVitality);
        Assert.Equal(state.ResourceStatistics.MaximumPosture, restored.State.ResourceStatistics.MaximumPosture);
        Assert.Equal(state.ResourceStatistics.PostureRecoveryRate, restored.State.ResourceStatistics.PostureRecoveryRate);
        Assert.Equal(state.ResourceStatistics.MaximumAura, restored.State.ResourceStatistics.MaximumAura);
        Assert.Equal(state.ResourceStatistics.MaximumMana, restored.State.ResourceStatistics.MaximumMana);
        Assert.Equal(state.ResourceStatistics.MaximumPrana, restored.State.ResourceStatistics.MaximumPrana);
        Assert.Equal(state.ResourceStatistics.MaximumNaturalEnergy, restored.State.ResourceStatistics.MaximumNaturalEnergy);
        Assert.Equal(state.ResourceStatistics.MaximumAstralPower, restored.State.ResourceStatistics.MaximumAstralPower);
        Assert.Equal(state.ResourceStatistics.MaximumAbyssalEnergy, restored.State.ResourceStatistics.MaximumAbyssalEnergy);
        Assert.True(restored.IsActive);
        Assert.Equal("combatant.temporal", section.SectionId);
        Assert.Equal(1, section.SchemaVersion);
    }

    [Fact]
    public void Read_RejectsUnsupportedSchemaVersion()
    {
        using var document = JsonDocument.Parse("[]");
        var section = new SaveSectionData(CombatantSaveSectionCodec.SectionId, 99, document.RootElement);

        Assert.Throws<InvalidDataException>(() => CombatantSaveSectionCodec.Read(section));
    }

    [Fact]
    public async Task Read_RejectsDuplicateCombatantIdentity()
    {
        var store = new InMemoryCombatTemporalStateStore();
        store.Register(CreateState());
        var exporter = CombatantSaveSectionCodec.CreateExporter(store);
        var payload = await exporter.ExportAsync();
        var array = JsonNode.Parse(payload.GetRawText())!.AsArray();
        array.Add(array[0]!.DeepClone());
        var duplicatePayload = JsonSerializer.SerializeToElement(array);
        var section = new SaveSectionData(
            CombatantSaveSectionCodec.SectionId,
            CombatantSaveSectionCodec.CurrentSchemaVersion,
            duplicatePayload);

        Assert.Throws<InvalidDataException>(() => CombatantSaveSectionCodec.Read(section));
    }

    [Fact]
    public void Read_RejectsNullCombatantRecords()
    {
        using var document = JsonDocument.Parse("[null]");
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
