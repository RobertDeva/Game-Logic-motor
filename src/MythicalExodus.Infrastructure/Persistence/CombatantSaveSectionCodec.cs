using System.Text.Json;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Exploratory codec for combatant temporal records. This is NOT a player-save section
/// and must not be registered in the recoverable player .sav exporter registry.
/// Combatant records currently mix player and enemy runtime state; their persistence
/// ownership must be separated before any production export or restore is introduced.
/// </summary>
public static class CombatantSaveSectionCodec
{
    public const string SectionId = "combatant.temporal";
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new();

    public static ISaveSectionExporter CreateExporter(ICombatTemporalStateStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        return new Exporter(store);
    }

    public static IReadOnlyList<CombatantSaveRecord> Read(SaveSectionData section)
    {
        ArgumentNullException.ThrowIfNull(section);
        if (!string.Equals(section.SectionId, SectionId, StringComparison.Ordinal))
            throw new InvalidDataException($"Expected save section '{SectionId}', received '{section.SectionId}'.");
        if (section.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported schema version {section.SchemaVersion} for '{SectionId}'.");
        if (section.Payload.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"Save section '{SectionId}' must contain a JSON array.");

        var records = section.Payload.Deserialize<CombatantRecord[]>(JsonOptions)
            ?? throw new InvalidDataException("The combatant save section payload is null.");
        var result = new List<CombatantSaveRecord>(records.Length);
        var identities = new HashSet<EntityId>();

        foreach (var record in records)
        {
            if (record is null)
                throw new InvalidDataException("The combatant save section contains a null record.");
            if (!Guid.TryParse(record.EntityId, out var rawId) || rawId == Guid.Empty)
                throw new InvalidDataException($"Invalid combatant entity identifier '{record.EntityId}'.");
            var entityId = new EntityId(rawId);
            if (!identities.Add(entityId))
                throw new InvalidDataException($"Duplicate combatant '{entityId}' in the save section.");

            try
            {
                var resources = new CombatantResourceState(
                    new VitalityTrack(record.Resources.VitalityBars.Select(FromResource)),
                    FromResource(record.Resources.Posture));
                var statistics = new ResourceStatisticsContract(
                    new DerivedValue<VitalityPointsUnit>(record.Statistics.MaximumVitality),
                    new DerivedValue<PosturePointsUnit>(record.Statistics.MaximumPosture),
                    new DerivedValue<PercentPerSecondUnit>(record.Statistics.PostureRecoveryRate),
                    new DerivedValue<EnergyUnitsUnit>(record.Statistics.MaximumAura),
                    new DerivedValue<EnergyUnitsUnit>(record.Statistics.MaximumMana),
                    new DerivedValue<EnergyUnitsUnit>(record.Statistics.MaximumPrana),
                    new DerivedValue<EnergyUnitsUnit>(record.Statistics.MaximumNaturalEnergy),
                    new DerivedValue<EnergyUnitsUnit>(record.Statistics.MaximumAstralPower),
                    new DerivedValue<EnergyUnitsUnit>(record.Statistics.MaximumAbyssalEnergy));

                result.Add(new CombatantSaveRecord(
                    new CombatTemporalState(
                        entityId,
                        resources,
                        statistics,
                        record.ImpactDebt,
                        record.DebtCapacity,
                        record.DebtDecayTimeSeconds,
                        new SimulationInstant(record.LastProcessedTick),
                        record.PressureReceivedSinceLastUpdate,
                        record.Revision),
                    record.IsActive));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException($"Combatant '{entityId}' violates domain invariants.", exception);
            }
            catch (NullReferenceException exception)
            {
                throw new InvalidDataException($"Combatant '{entityId}' has an incomplete save record.", exception);
            }
        }

        return Array.AsReadOnly(result.ToArray());
    }

    private static ResourceRecord ToResource(ResourcePool resource) =>
        new(resource.Id.Value, resource.Current, resource.Maximum);

    private static ResourcePool FromResource(ResourceRecord resource) =>
        new(new ResourceId(resource.Id), resource.Current, resource.Maximum);

    private sealed class Exporter(ICombatTemporalStateStore store) : ISaveSectionExporter
    {
        public string SectionId => CombatantSaveSectionCodec.SectionId;
        public int SchemaVersion => CurrentSchemaVersion;

        public ValueTask<JsonElement> ExportAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var active = store.GetActiveCombatants().Select(state => state.EntityId).ToHashSet();
            var records = store.GetAllCombatants()
                .OrderBy(state => state.EntityId.Value)
                .Select(state => new CombatantRecord(
                    state.EntityId.Value.ToString("D"),
                    new CombatantResourcesRecord(
                        state.Resources.Vitality.Bars.Select(ToResource).ToArray(),
                        ToResource(state.Resources.Posture)),
                    new ResourceStatisticsRecord(
                        state.ResourceStatistics.MaximumVitality.Value,
                        state.ResourceStatistics.MaximumPosture.Value,
                        state.ResourceStatistics.PostureRecoveryRate.Value,
                        state.ResourceStatistics.MaximumAura.Value,
                        state.ResourceStatistics.MaximumMana.Value,
                        state.ResourceStatistics.MaximumPrana.Value,
                        state.ResourceStatistics.MaximumNaturalEnergy.Value,
                        state.ResourceStatistics.MaximumAstralPower.Value,
                        state.ResourceStatistics.MaximumAbyssalEnergy.Value),
                    state.ImpactDebt,
                    state.DebtCapacity,
                    state.DebtDecayTimeSeconds,
                    state.LastProcessedAt.Tick,
                    state.PressureReceivedSinceLastUpdate,
                    state.Revision,
                    active.Contains(state.EntityId)))
                .ToArray();
            return ValueTask.FromResult(JsonSerializer.SerializeToElement(records, JsonOptions));
        }
    }

    private sealed record ResourceRecord(string Id, decimal Current, decimal Maximum);
    private sealed record CombatantResourcesRecord(ResourceRecord[] VitalityBars, ResourceRecord Posture);
    private sealed record ResourceStatisticsRecord(
        decimal MaximumVitality,
        decimal MaximumPosture,
        decimal PostureRecoveryRate,
        decimal MaximumAura,
        decimal MaximumMana,
        decimal MaximumPrana,
        decimal MaximumNaturalEnergy,
        decimal MaximumAstralPower,
        decimal MaximumAbyssalEnergy);
    private sealed record CombatantRecord(
        string EntityId,
        CombatantResourcesRecord Resources,
        ResourceStatisticsRecord Statistics,
        decimal ImpactDebt,
        decimal DebtCapacity,
        decimal DebtDecayTimeSeconds,
        long LastProcessedTick,
        bool PressureReceivedSinceLastUpdate,
        long Revision,
        bool IsActive);
}

public sealed record CombatantSaveRecord(CombatTemporalState State, bool IsActive);
