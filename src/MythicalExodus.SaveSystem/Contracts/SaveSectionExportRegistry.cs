namespace MythicalExodus.SaveSystem.Contracts;

/// <summary>
/// Collects subsystem-owned sections into a deterministic complete-save payload.
/// It rejects duplicate owners and invalid exporter contracts before a transaction
/// can reach the durable store.
/// </summary>
public sealed class SaveSectionExportRegistry
{
    private readonly IReadOnlyList<ISaveSectionExporter> _exporters;

    public SaveSectionExportRegistry(IEnumerable<ISaveSectionExporter> exporters)
    {
        ArgumentNullException.ThrowIfNull(exporters);
        var materialized = exporters.ToArray();
        if (materialized.Any(exporter => exporter is null))
            throw new ArgumentException("Save section exporters cannot contain null entries.", nameof(exporters));

        foreach (var exporter in materialized)
        {
            if (string.IsNullOrWhiteSpace(exporter.SectionId))
                throw new ArgumentException("Every save section exporter requires a stable section identifier.", nameof(exporters));
            if (exporter.SchemaVersion <= 0)
                throw new ArgumentException($"Save section exporter '{exporter.SectionId}' has an invalid schema version.", nameof(exporters));
        }

        var duplicate = materialized
            .GroupBy(exporter => exporter.SectionId.Trim(), StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
            throw new ArgumentException($"Multiple subsystem exporters claim section '{duplicate.Key}'.", nameof(exporters));

        _exporters = Array.AsReadOnly(materialized
            .OrderBy(exporter => exporter.SectionId, StringComparer.Ordinal)
            .ToArray());
    }

    /// <summary>Exports every registered subsystem in stable section-ID order.</summary>
    public async ValueTask<IReadOnlyList<SaveSectionData>> ExportAllAsync(
        CancellationToken cancellationToken = default)
    {
        var sections = new List<SaveSectionData>(_exporters.Count);
        foreach (var exporter in _exporters)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var payload = await exporter.ExportAsync(cancellationToken).ConfigureAwait(false);
            if (payload.ValueKind is System.Text.Json.JsonValueKind.Undefined)
                throw new InvalidDataException($"Save section exporter '{exporter.SectionId}' returned an undefined JSON payload.");

            sections.Add(new SaveSectionData(exporter.SectionId, exporter.SchemaVersion, payload));
        }

        return Array.AsReadOnly(sections.ToArray());
    }
}
