using System.Text.Json;
using MythicalExodus.Application.Persistence;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Versioned player-owned projection of Vitality and Posture. It intentionally
/// does not serialize CombatTemporalState or any encounter execution metadata.
/// </summary>
public static class PlayerCombatSurvivalSectionCodec
{
    public const string SectionId = "player.combat-survival";
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new();

    public static ISaveSectionExporter CreateExporter(IPlayerCombatSurvivalStateRepository repository) =>
        new Exporter(repository);

    public static IReadOnlyList<PlayerCombatSurvivalState> Read(SaveSectionData section)
    {
        ArgumentNullException.ThrowIfNull(section);
        if (!string.Equals(section.SectionId, SectionId, StringComparison.Ordinal))
            throw new InvalidDataException($"Expected save section '{SectionId}', received '{section.SectionId}'.");
        if (section.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported schema version {section.SchemaVersion} for '{SectionId}'.");
        if (section.Payload.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"Save section '{SectionId}' must contain a JSON array.");

        var records = section.Payload.Deserialize<SurvivalRecord[]>(JsonOptions)
            ?? throw new InvalidDataException("The player combat-survival payload is null.");
        var states = new List<PlayerCombatSurvivalState>(records.Length);
        var playerIds = new HashSet<EntityId>();

        foreach (var record in records)
        {
            if (record is null)
                throw new InvalidDataException("The player combat-survival section contains a null record.");

            var playerId = ParseEntityId(record.PlayerId);
            if (!playerIds.Add(playerId))
                throw new InvalidDataException($"Duplicate player combat-survival state '{playerId}'.");
            if (record.VitalityBars is null)
                throw new InvalidDataException($"Player '{playerId}' has no Vitality bar collection.");
            if (record.Posture is null)
                throw new InvalidDataException($"Player '{playerId}' has no Posture pool.");

            try
            {
                var vitality = new VitalityTrack(record.VitalityBars.Select(RestorePool));
                var posture = RestorePool(record.Posture);
                var resources = new CombatantResourceState(vitality, posture);
                states.Add(new PlayerCombatSurvivalState(playerId, resources, record.Revision));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException(
                    $"Player combat-survival state '{playerId}' violates domain invariants.", exception);
            }
        }

        return Array.AsReadOnly(states.OrderBy(state => state.PlayerId.Value).ToArray());
    }

    private static EntityId ParseEntityId(string value)
    {
        if (!Guid.TryParse(value, out var id) || id == Guid.Empty)
            throw new InvalidDataException($"Invalid player entity identifier '{value}'.");
        return new EntityId(id);
    }

    private static ResourcePool RestorePool(PoolRecord record)
    {
        if (record is null)
            throw new InvalidDataException("A persisted survival resource is null.");
        return new ResourcePool(new ResourceId(record.Id), record.Current, record.Maximum);
    }

    private static PoolRecord ToPool(ResourcePool pool) =>
        new(pool.Id.Value, pool.Current, pool.Maximum);

    private sealed class Exporter(IPlayerCombatSurvivalStateRepository repository) : ISaveSectionExporter
    {
        public string SectionId => PlayerCombatSurvivalSectionCodec.SectionId;
        public int SchemaVersion => CurrentSchemaVersion;

        public ValueTask<JsonElement> ExportAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(repository);
            var records = repository.LoadAllCombatSurvivalStates()
                .OrderBy(state => state.PlayerId.Value)
                .Select(state => new SurvivalRecord(
                    state.PlayerId.ToString(),
                    state.Revision,
                    state.Resources.Vitality.Bars.Select(ToPool).ToArray(),
                    ToPool(state.Resources.Posture)))
                .ToArray();
            return ValueTask.FromResult(JsonSerializer.SerializeToElement(records, JsonOptions));
        }
    }

    private sealed record PoolRecord(string Id, decimal Current, decimal Maximum);
    private sealed record SurvivalRecord(string PlayerId, long Revision, PoolRecord[] VitalityBars, PoolRecord Posture);
}
