using System.Text.Json;
using System.Text.Json.Serialization;
using MythicalExodus.Application.Content;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Infrastructure.Content;

/// <summary>
/// Loads a complete, validated combatant profile pack from a versioned JSON document.
/// A catalog instance is an immutable snapshot; reload by constructing a new instance.
/// </summary>
public sealed class JsonCombatantProfileCatalog : ICombatantProfileCatalog
{
    private const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();
    private readonly Dictionary<ContentId, CombatantProfile> _profiles;

    public JsonCombatantProfileCatalog(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var fullPath = Path.GetFullPath(filePath);
        var json = File.ReadAllText(fullPath);
        var document = JsonSerializer.Deserialize<CombatantProfileDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("The combatant content document is empty or invalid.");

        if (document.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Combatant content schema {document.SchemaVersion} is unsupported; current schema is {CurrentSchemaVersion}.");
        }

        if (document.Profiles is null)
            throw new InvalidDataException("The combatant content document must contain a profiles array.");

        _profiles = new Dictionary<ContentId, CombatantProfile>();
        foreach (var persisted in document.Profiles)
        {
            if (persisted is null)
                throw new InvalidDataException("The combatant content document contains a null profile.");

            var profile = RestoreProfile(persisted);
            if (!_profiles.TryAdd(profile.Id, profile))
                throw new InvalidDataException($"Duplicate combatant profile identifier '{profile.Id}'.");
        }

        Profiles = Array.AsReadOnly(_profiles.Values.OrderBy(profile => profile.Id.Value, StringComparer.Ordinal).ToArray());
    }

    public IReadOnlyList<CombatantProfile> Profiles { get; }

    public CombatantProfile? Find(ContentId id) =>
        id.IsValid && _profiles.TryGetValue(id, out var profile) ? profile : null;

    public CombatantProfile GetRequired(ContentId id) =>
        Find(id) ?? throw new KeyNotFoundException($"Combatant profile '{id}' was not found.");

    private static CombatantProfile RestoreProfile(PersistedCombatantProfile persisted)
    {
        try
        {
            return new CombatantProfile(
                new ContentId(persisted.Id),
                persisted.Version,
                persisted.Role,
                RestoreAttributes(persisted.Attributes),
                persisted.ImpactDebtCapacity,
                persisted.ImpactDebtDecayTimeSeconds,
                persisted.VitalityBarMaximums,
                persisted.MaximumPosture,
                persisted.HasShield,
                persisted.EquipmentAbsorptionLog,
                persisted.GuardAlignmentLog,
                RestoreBodyCollisionMap(persisted.BodyCollisionZones));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException(
                $"Combatant profile '{persisted.Id}' violates content invariants.",
                exception);
        }
    }


    private static CombatBodyCollisionMap? RestoreBodyCollisionMap(PersistedBodyCollisionZone[]? persistedZones)
    {
        if (persistedZones is null)
            return null;
        try
        {
            return new CombatBodyCollisionMap(persistedZones.Select(zone =>
            {
                if (zone is null)
                    throw new ArgumentException("Body collision zones cannot contain null entries.");
                ICombatLocalCollisionShape shape = zone.Shape switch
                {
                    "sphere" => new CombatLocalSphere(
                        new CombatVector3(
                            Required(zone.CenterX, zone.Id, "centerX"),
                            Required(zone.CenterY, zone.Id, "centerY"),
                            Required(zone.CenterZ, zone.Id, "centerZ")),
                        Required(zone.Radius, zone.Id, "radius")),
                    "capsule" => new CombatLocalCapsule(
                        new CombatVector3(
                            Required(zone.StartX, zone.Id, "startX"),
                            Required(zone.StartY, zone.Id, "startY"),
                            Required(zone.StartZ, zone.Id, "startZ")),
                        new CombatVector3(
                            Required(zone.EndX, zone.Id, "endX"),
                            Required(zone.EndY, zone.Id, "endY"),
                            Required(zone.EndZ, zone.Id, "endZ")),
                        Required(zone.Radius, zone.Id, "radius")),
                    _ => throw new ArgumentException($"Body zone '{zone.Id}' has unsupported shape '{zone.Shape}'.")
                };
                return new CombatBodyCollisionZone(zone.Id, shape);
            }));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("The combatant body collision map violates its content invariants.", exception);
        }
    }

    private static decimal Required(decimal? value, string zoneId, string field) =>
        value ?? throw new ArgumentException($"Body zone '{zoneId}' is missing required field '{field}'.");

    private static CharacterAttributes RestoreAttributes(PersistedAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        return new CharacterAttributes(
            attributes.Vitality,
            attributes.Strength,
            attributes.Agility,
            attributes.Endurance,
            attributes.Willpower,
            attributes.Rupture,
            attributes.Dexterity,
            attributes.Harmony);
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = false
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }

    private sealed record CombatantProfileDocument(
        int SchemaVersion,
        PersistedCombatantProfile[]? Profiles);

    private sealed record PersistedCombatantProfile(
        string Id,
        int Version,
        CombatantRole Role,
        PersistedAttributes Attributes,
        decimal ImpactDebtCapacity,
        decimal ImpactDebtDecayTimeSeconds,
        decimal[]? VitalityBarMaximums,
        decimal? MaximumPosture,
        bool HasShield,
        decimal EquipmentAbsorptionLog,
        decimal GuardAlignmentLog,
        PersistedBodyCollisionZone[]? BodyCollisionZones = null);

    private sealed record PersistedBodyCollisionZone(
        string Id,
        string Shape,
        decimal? Radius = null,
        decimal? CenterX = null,
        decimal? CenterY = null,
        decimal? CenterZ = null,
        decimal? StartX = null,
        decimal? StartY = null,
        decimal? StartZ = null,
        decimal? EndX = null,
        decimal? EndY = null,
        decimal? EndZ = null);

    private sealed record PersistedAttributes(
        int Vitality,
        int Strength,
        int Agility,
        int Endurance,
        int Willpower,
        int Rupture,
        int Dexterity,
        int Harmony);
}
