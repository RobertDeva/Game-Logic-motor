namespace MythicalExodus.SaveSystem.Contracts;

/// <summary>Last committed player-resumable data for one save slot.</summary>
public sealed class SaveSnapshot
{
    public SaveSlotId SlotId { get; }
    public string GameId { get; }
    public string SaveId { get; }
    public int FormatVersion { get; }
    public long Revision { get; }
    public DateTimeOffset SavedAtUtc { get; }
    public IReadOnlyList<SaveSectionData> Sections { get; }

    public SaveSnapshot(
        SaveSlotId slotId,
        string gameId,
        string saveId,
        int formatVersion,
        long revision,
        DateTimeOffset savedAtUtc,
        IEnumerable<SaveSectionData> sections)
    {
        if (string.IsNullOrWhiteSpace(gameId))
            throw new ArgumentException("A game identifier is required.", nameof(gameId));
        if (string.IsNullOrWhiteSpace(saveId))
            throw new ArgumentException("A save identifier is required.", nameof(saveId));
        if (formatVersion <= 0)
            throw new ArgumentOutOfRangeException(nameof(formatVersion));
        if (revision <= 0)
            throw new ArgumentOutOfRangeException(nameof(revision));
        ArgumentNullException.ThrowIfNull(sections);

        SlotId = slotId;
        GameId = gameId;
        SaveId = saveId;
        FormatVersion = formatVersion;
        Revision = revision;
        SavedAtUtc = savedAtUtc.ToUniversalTime();
        Sections = Array.AsReadOnly(sections
            .OrderBy(section => section.SectionId, StringComparer.Ordinal)
            .ToArray());
    }
}
