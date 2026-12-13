using System.Text.Json;
using System.Text.Json.Serialization;
using MythicalExodus.Domain.Combat.WeaponArts;

namespace MythicalExodus.Infrastructure.Content;

/// <summary>Loads a versioned weapon-art content file into an immutable domain definition.</summary>
public sealed class JsonWeaponArtCatalog
{
    private const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public WeaponArtDefinition Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var json = File.ReadAllText(Path.GetFullPath(filePath));
        var document = JsonSerializer.Deserialize<WeaponArtDocument>(json, Options)
            ?? throw new InvalidDataException("The weapon-art content document is empty or invalid.");

        if (document.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Weapon-art schema {document.SchemaVersion} is unsupported.");
        if (document.Art is null)
            throw new InvalidDataException("The weapon-art document must contain an art definition.");

        try
        {
            var movements = document.Art.Movements.Select(item =>
                new WeaponArtMovement(
                    item.Id, item.Name, item.Category, item.Provenance, item.StartStates,
                    item.DurationMilliseconds, item.RootMotionX, item.RootMotionZ,
                    item.ActiveWindows.Select(window => new ActiveWindow(window.Start, window.End)).ToArray(),
                    item.TargetSectors, item.VitalityDamage, item.PosturePressure,
                    item.RecoveryMilliseconds, item.CollisionProfile, item.Notes)).ToArray();

            return new WeaponArtDefinition(
                new WeaponArtId(document.Art.Id),
                document.Art.Version,
                document.Art.Weapon,
                document.Art.ClassIdentity,
                document.Art.SimulationFrequencyHz,
                document.Art.Guards,
                movements,
                document.Art.TransitionRules,
                document.Art.Geometry is null
                    ? throw new InvalidDataException("The weapon-art document must declare physical geometry.")
                    : new WeaponGeometryDefinition(
                        document.Art.Geometry.Units,
                        document.Art.Geometry.TotalLength,
                        document.Art.Geometry.BladeLength,
                        document.Art.Geometry.GripLength,
                        document.Art.Geometry.GuardWidth,
                        document.Art.Geometry.BladeSweepRadius,
                        document.Art.Geometry.PointRadius,
                        document.Art.Geometry.GuardRadius,
                        document.Art.Geometry.PommelRadius,
                        document.Art.Geometry.SubstepsPerTick,
                        document.Art.Geometry.SubstepThresholdMeters));
        }
        catch (Exception exception) when (exception is ArgumentException or NullReferenceException)
        {
            throw new InvalidDataException("The weapon-art document violates its domain invariants.", exception);
        }
    }

    private sealed record WeaponArtDocument(int SchemaVersion, PersistedWeaponArt? Art);
    private sealed record PersistedWeaponArt(
        string Id, int Version, string Weapon, string ClassIdentity, int SimulationFrequencyHz,
        string[] Guards, PersistedMovement[] Movements, string[] TransitionRules,
        PersistedWeaponGeometry? Geometry);
    private sealed record PersistedWeaponGeometry(
        string Units, decimal TotalLength, decimal BladeLength, decimal GripLength, decimal GuardWidth,
        decimal BladeSweepRadius, decimal PointRadius, decimal GuardRadius, decimal PommelRadius,
        int SubstepsPerTick, decimal SubstepThresholdMeters);
    private sealed record PersistedMovement(
        string Id, string Name, string Category, string Provenance, string[] StartStates,
        int DurationMilliseconds, decimal RootMotionX, decimal RootMotionZ,
        PersistedWindow[] ActiveWindows, string[] TargetSectors, decimal VitalityDamage,
        decimal PosturePressure, int RecoveryMilliseconds, string CollisionProfile, string Notes);
    private sealed record PersistedWindow(decimal Start, decimal End);
}
