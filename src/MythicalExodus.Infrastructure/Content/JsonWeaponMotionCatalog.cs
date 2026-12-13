using System.Text.Json;
using System.Text.Json.Serialization;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Combat.WeaponArts;

namespace MythicalExodus.Infrastructure.Content;

/// <summary>
/// Loads exact-tick authored weapon poses. The loader validates the complete asset
/// against its weapon-art catalogue and never synthesizes missing samples.
/// </summary>
public sealed class JsonWeaponMotionCatalog
{
    private const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public IReadOnlyDictionary<string, CombatWeaponPoseTrack> Load(
        string filePath,
        WeaponArtDefinition weaponArt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(weaponArt);

        MotionDocument document;
        try
        {
            document = JsonSerializer.Deserialize<MotionDocument>(
                File.ReadAllText(Path.GetFullPath(filePath)), Options)
                ?? throw new InvalidDataException("The weapon-motion document is empty.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The weapon-motion document is malformed or contains unsupported fields.", exception);
        }

        if (document.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Weapon-motion schema {document.SchemaVersion} is unsupported.");
        if (!string.Equals(document.WeaponArtId, weaponArt.Id.Value, StringComparison.Ordinal) ||
            document.WeaponArtVersion != weaponArt.Version)
            throw new InvalidDataException("The weapon-motion asset does not match the supplied weapon-art identity and version.");
        if (document.SimulationFrequencyHz != weaponArt.SimulationFrequencyHz)
            throw new InvalidDataException("Weapon-motion and weapon-art simulation frequencies must match.");
        if (document.CoordinateFrame is null ||
            !string.Equals(document.CoordinateFrame.Origin, "guard-centre", StringComparison.Ordinal) ||
            document.CoordinateFrame.Axes is null ||
            !string.Equals(document.CoordinateFrame.Axes.X, "right", StringComparison.Ordinal) ||
            !string.Equals(document.CoordinateFrame.Axes.Y, "up", StringComparison.Ordinal) ||
            !string.Equals(document.CoordinateFrame.Axes.Z, "forward", StringComparison.Ordinal) ||
            !string.Equals(document.CoordinateFrame.BladeDirection, "+Z", StringComparison.Ordinal))
            throw new InvalidDataException("The weapon-motion coordinate frame is not the supported guard-centred frame.");
        if (document.Tracks is null || document.Tracks.Length != weaponArt.Movements.Count)
            throw new InvalidDataException("The motion asset must contain exactly one track for every catalogue movement.");

        var result = new Dictionary<string, CombatWeaponPoseTrack>(StringComparer.Ordinal);
        foreach (var track in document.Tracks)
        {
            if (track is null || string.IsNullOrWhiteSpace(track.ActionId))
                throw new InvalidDataException("Every motion track must identify a catalogue action.");
            var movement = weaponArt.FindMovement(track.ActionId)
                ?? throw new InvalidDataException($"Motion track '{track.ActionId}' has no matching catalogue movement.");
            if (!result.TryAdd(track.ActionId, BuildTrack(track, movement)))
                throw new InvalidDataException($"Duplicate motion track '{track.ActionId}'.");
        }

        foreach (var movement in weaponArt.Movements)
            if (!result.ContainsKey(movement.Id))
                throw new InvalidDataException($"Motion track '{movement.Id}' is missing.");

        return new System.Collections.ObjectModel.ReadOnlyDictionary<string, CombatWeaponPoseTrack>(result);
    }

    private static CombatWeaponPoseTrack BuildTrack(MotionTrack track, WeaponArtMovement movement)
    {
        if (track.DurationTicks != movement.DurationTicks)
            throw new InvalidDataException($"Motion duration for '{movement.Id}' does not match its catalogue action.");
        if (track.Keyframes is null || track.Keyframes.Length != movement.DurationTicks + 1)
            throw new InvalidDataException($"Motion track '{movement.Id}' must explicitly author every tick from zero through its duration.");
        if (track.ActiveWindows is null || track.ActiveWindows.Length != movement.ActiveWindows.Count)
            throw new InvalidDataException($"Active windows for '{movement.Id}' do not match its catalogue action.");

        for (var index = 0; index < movement.ActiveWindows.Count; index++)
        {
            var actual = track.ActiveWindows[index];
            var expected = movement.ActiveWindows[index];
            if (actual is null || actual.Start != expected.Start || actual.End != expected.End)
                throw new InvalidDataException($"Active windows for '{movement.Id}' differ from its catalogue action.");
        }

        var frames = new CombatWeaponPoseKeyframe[track.Keyframes.Length];
        for (var index = 0; index < track.Keyframes.Length; index++)
        {
            var frame = track.Keyframes[index];
            if (frame is null || frame.Tick != index)
                throw new InvalidDataException($"Motion track '{movement.Id}' has a missing, duplicate, or unordered tick.");
            var origin = Vector(frame.Origin, "origin", movement.Id);
            var right = Vector(frame.Right, "right", movement.Id);
            var up = Vector(frame.Up, "up", movement.Id);
            var forward = Vector(frame.Forward, "forward", movement.Id);
            var edge = Vector(frame.EdgeDirection, "edgeDirection", movement.Id);
            var point = Vector(frame.PointAxis, "pointAxis", movement.Id);
            if (!IsUnit(edge) || !IsUnit(point))
                throw new InvalidDataException($"Motion track '{movement.Id}' has a non-unit edge or point axis.");
            if (string.IsNullOrWhiteSpace(frame.Phase))
                throw new InvalidDataException($"Motion track '{movement.Id}' contains an unnamed action phase.");

            try
            {
                frames[index] = new CombatWeaponPoseKeyframe(
                    frame.Tick, new CombatWeaponPose(origin, right, up, forward), edge, point);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException($"Motion track '{movement.Id}' contains an invalid weapon basis at tick {frame.Tick}.", exception);
            }
        }

        return new CombatWeaponPoseTrack(new ActionId(movement.Id), frames);
    }

    private static CombatVector3 Vector(decimal[]? values, string name, string actionId)
    {
        if (values is null || values.Length != 3)
            throw new InvalidDataException($"Motion vector '{name}' in '{actionId}' must contain exactly three coordinates.");
        return new CombatVector3(values[0], values[1], values[2]);
    }

    private static bool IsUnit(CombatVector3 value) =>
        Math.Abs(Dot(value, value) - 1m) <= 0.0001m;

    private static decimal Dot(CombatVector3 first, CombatVector3 second) =>
        (first.X * second.X) + (first.Y * second.Y) + (first.Z * second.Z);

    private sealed record MotionDocument(
        int SchemaVersion, string AssetId, string WeaponArtId, int WeaponArtVersion,
        int SimulationFrequencyHz, CoordinateFrame? CoordinateFrame, string AuthoringMethod, string HistoricalDisclaimer, MotionTrack[]? Tracks);
    private sealed record CoordinateFrame(string Origin, Axes? Axes, string BladeDirection);
    private sealed record Axes(string X, string Y, string Z);
    private sealed record MotionTrack(
        string ActionId, string SourceProvenance, string Reconstruction, string Style,
        int DurationTicks, MotionWindow[]? ActiveWindows, MotionFrame[]? Keyframes);
    private sealed record MotionWindow(decimal Start, decimal End);
    private sealed record MotionFrame(
        int Tick, decimal[]? Origin, decimal[]? Right, decimal[]? Up, decimal[]? Forward,
        decimal[]? EdgeDirection, decimal[]? PointAxis, string Phase);
}
