namespace MythicalExodus.SaveSystem.Contracts;

/// <summary>
/// Complete replacement of the persistent data for one slot.
/// All sections in this transaction must be committed together or not at all.
/// </summary>
public sealed class SaveTransaction
{
    public SaveSlotId SlotId { get; }
    public string GameId { get; }
    public string SaveId { get; }
    public int FormatVersion { get; }
    public DateTimeOffset SavedAtUtc { get; }
    public long? ExpectedRevision { get; }
    public IReadOnlyList<SaveSectionData> Sections { get; }

    public SaveTransaction(
        SaveSlotId slotId,
        string gameId,
        string saveId,
        int formatVersion,
        DateTimeOffset savedAtUtc,
        long? expectedRevision,
        IEnumerable<SaveSectionData> sections)
    {
        if (string.IsNullOrWhiteSpace(slotId.Value))
            throw new ArgumentException("A valid save slot identifier is required.", nameof(slotId));
        if (string.IsNullOrWhiteSpace(gameId))
            throw new ArgumentException("A game identifier is required.", nameof(gameId));
        if (string.IsNullOrWhiteSpace(saveId))
            throw new ArgumentException("A save identifier is required.", nameof(saveId));
        if (formatVersion <= 0)
            throw new ArgumentOutOfRangeException(nameof(formatVersion), "The save format version must be positive.");
        if (expectedRevision is < 0)
            throw new ArgumentOutOfRangeException(nameof(expectedRevision));
        ArgumentNullException.ThrowIfNull(sections);

        var materializedSections = sections.ToArray();
        if (materializedSections.Any(section => section is null))
            throw new ArgumentException("Save sections cannot contain null entries.", nameof(sections));

        var duplicateId = materializedSections
            .GroupBy(section => section.SectionId, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateId is not null)
            throw new ArgumentException($"Duplicate save section identifier '{duplicateId.Key}'.", nameof(sections));

        SlotId = slotId;
        GameId = gameId.Trim();
        SaveId = saveId.Trim();
        FormatVersion = formatVersion;
        SavedAtUtc = savedAtUtc.ToUniversalTime();
        ExpectedRevision = expectedRevision;
        Sections = Array.AsReadOnly(materializedSections
            .OrderBy(section => section.SectionId, StringComparer.Ordinal)
            .ToArray());
    }
}
