using System.Text.Json;

namespace MythicalExodus.SaveSystem.Contracts;

/// <summary>
/// Opaque, versioned JSON data contributed by one game subsystem.
/// The save system stores and returns this payload without interpreting its meaning.
/// </summary>
public sealed class SaveSectionData
{
    public string SectionId { get; }
    public int SchemaVersion { get; }
    public JsonElement Payload { get; }

    public SaveSectionData(string sectionId, int schemaVersion, JsonElement payload)
    {
        if (string.IsNullOrWhiteSpace(sectionId))
            throw new ArgumentException("A stable section identifier is required.", nameof(sectionId));
        if (schemaVersion <= 0)
            throw new ArgumentOutOfRangeException(nameof(schemaVersion), "The section schema version must be positive.");
        if (payload.ValueKind is JsonValueKind.Undefined)
            throw new ArgumentException("A defined JSON payload is required.", nameof(payload));

        SectionId = sectionId.Trim();
        SchemaVersion = schemaVersion;
        Payload = payload.Clone();
    }
}
