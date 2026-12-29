using System.Text.Json;

namespace MythicalExodus.SaveSystem.Contracts;

/// <summary>
/// Exports one subsystem-owned, versioned section for a complete player save.
/// Implementations own the meaning and serialization of their payload; the save
/// system treats it as opaque JSON.
/// </summary>
public interface ISaveSectionExporter
{
    /// <summary>Stable, globally unique identifier for this subsystem's section.</summary>
    string SectionId { get; }

    /// <summary>Current schema version emitted by this exporter.</summary>
    int SchemaVersion { get; }

    /// <summary>Exports the subsystem's current player-resumable state.</summary>
    ValueTask<JsonElement> ExportAsync(CancellationToken cancellationToken = default);
}
