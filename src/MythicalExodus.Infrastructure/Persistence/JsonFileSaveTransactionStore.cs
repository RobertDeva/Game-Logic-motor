using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Atomic JSON .sav adapter for the independent player-save transaction contract.
/// Slot names are mapped to stable file names and every commit uses revision compare-and-swap.
/// </summary>
public sealed class JsonFileSaveTransactionStore : ISaveTransactionStore, IPlayerSaveCombatLeaseStorage
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _directoryPath;
    private readonly ConcurrentDictionary<string, GameSaveCombatLease> _combatLeases = new(StringComparer.Ordinal);

    public JsonFileSaveTransactionStore(string directoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        _directoryPath = Path.GetFullPath(directoryPath);
        Directory.CreateDirectory(_directoryPath);
    }

    public ValueTask<SaveSnapshot?> LoadAsync(
        SaveSlotId slotId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateSlot(slotId);
        var path = GetSlotPath(slotId);
        if (!File.Exists(path))
            return ValueTask.FromResult<SaveSnapshot?>(null);

        var document = DeserializeDocument(File.ReadAllText(path), slotId);
        var snapshot = new SaveSnapshot(
            slotId,
            document.GameId,
            document.SaveId,
            document.FormatVersion,
            document.Revision,
            document.SavedAtUtc,
            document.Sections.Select(section =>
                new SaveSectionData(section.SectionId, section.SchemaVersion, section.Payload)));
        return ValueTask.FromResult<SaveSnapshot?>(snapshot);
    }

    public ValueTask<SaveTransactionResult> CommitAsync(
        SaveTransaction transaction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateSlot(transaction.SlotId);

        var path = GetSlotPath(transaction.SlotId);
        using var writeLease = GetCombatLease(transaction.SlotId).AcquireForWrite();
        var currentRevision = File.Exists(path)
            ? DeserializeDocument(File.ReadAllText(path), transaction.SlotId).Revision
            : (long?)null;

        if (transaction.ExpectedRevision != currentRevision)
            return ValueTask.FromResult(new SaveTransactionResult(
                SaveTransactionStatus.RevisionConflict,
                currentRevision));

        var nextRevision = checked((currentRevision ?? 0) + 1);
        var document = new SaveDocument(
            transaction.SlotId.Value,
            transaction.GameId,
            transaction.SaveId,
            transaction.FormatVersion,
            nextRevision,
            transaction.SavedAtUtc,
            transaction.Sections.Select(section => new SaveSectionDocument(
                section.SectionId,
                section.SchemaVersion,
                section.Payload)).ToArray());

        var json = JsonSerializer.Serialize(document, JsonOptions);
        AtomicJsonFileWriter.Write(path, json, flushToDisk: true);
        return ValueTask.FromResult(new SaveTransactionResult(
            SaveTransactionStatus.Committed,
            nextRevision));
    }

    public void AcquireCombatLease(SaveSlotId slotId) => GetCombatLease(slotId).Acquire();

    public void ReleaseCombatLease(SaveSlotId slotId) => GetCombatLease(slotId).Release();

    private GameSaveCombatLease GetCombatLease(SaveSlotId slotId)
    {
        ValidateSlot(slotId);
        return _combatLeases.GetOrAdd(
            slotId.Value,
            _ => new GameSaveCombatLease(GetSlotPath(slotId) + ".combat.lock"));
    }

    private string GetSlotPath(SaveSlotId slotId)
    {
        var slotHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(slotId.Value)));
        return Path.Combine(_directoryPath, slotHash + ".sav");
    }

    private static void ValidateSlot(SaveSlotId slotId)
    {
        if (string.IsNullOrWhiteSpace(slotId.Value))
            throw new ArgumentException("A valid save slot identifier is required.", nameof(slotId));
    }

    private static SaveDocument DeserializeDocument(string json, SaveSlotId expectedSlotId)
    {
        var document = JsonSerializer.Deserialize<SaveDocument>(json, JsonOptions)
            ?? throw new InvalidDataException("The .sav document is empty or invalid.");

        if (!string.Equals(document.SlotId, expectedSlotId.Value, StringComparison.Ordinal))
            throw new InvalidDataException("The .sav document belongs to a different save slot.");
        if (document.FormatVersion <= 0 || document.Revision <= 0)
            throw new InvalidDataException("The .sav document has an invalid format version or revision.");
        if (string.IsNullOrWhiteSpace(document.GameId) || string.IsNullOrWhiteSpace(document.SaveId))
            throw new InvalidDataException("The .sav document is missing its game or save identity.");
        if (document.Sections is null)
            throw new InvalidDataException("The .sav document has no section collection.");

        var sectionIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in document.Sections)
        {
            if (section is null)
                throw new InvalidDataException("The .sav document contains a null section.");
            if (string.IsNullOrWhiteSpace(section.SectionId) || section.SchemaVersion <= 0 ||
                section.Payload.ValueKind is JsonValueKind.Undefined)
                throw new InvalidDataException("The .sav document contains an invalid section.");
            if (!sectionIds.Add(section.SectionId))
                throw new InvalidDataException($"The .sav document contains duplicate section '{section.SectionId}'.");
        }

        return document;
    }

    private sealed record SaveDocument(
        string SlotId,
        string GameId,
        string SaveId,
        int FormatVersion,
        long Revision,
        DateTimeOffset SavedAtUtc,
        SaveSectionDocument[] Sections);

    private sealed record SaveSectionDocument(
        string SectionId,
        int SchemaVersion,
        JsonElement Payload);
}
