using System.Text.Json;
using System.Text.Json.Serialization;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Infrastructure.Persistence;

/// <summary>
/// Exports impact idempotency receipts and pending delivery envelopes as one
/// versioned section. This is consistency metadata, not resumable encounter state.
/// </summary>
public static class CombatImpactLedgerSaveSectionCodec
{
    public const string SectionId = "combat.impact-ledger";
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new EntityIdJsonConverter());
        return options;
    }

    public static ISaveSectionExporter CreateExporter(ICombatImpactLedgerSnapshotSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new Exporter(source);
    }

    public static CombatImpactLedgerSnapshot Read(SaveSectionData section)
    {
        ArgumentNullException.ThrowIfNull(section);
        if (!string.Equals(section.SectionId, SectionId, StringComparison.Ordinal))
            throw new InvalidDataException($"Expected save section '{SectionId}', received '{section.SectionId}'.");
        if (section.SchemaVersion != CurrentSchemaVersion)
            throw new InvalidDataException($"Unsupported schema version {section.SchemaVersion} for '{SectionId}'.");
        if (section.Payload.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"Save section '{SectionId}' must contain a JSON object.");

        var record = section.Payload.Deserialize<LedgerRecord>(JsonOptions)
            ?? throw new InvalidDataException("The impact ledger section payload is null.");
        if (record.CommittedImpacts is null || record.PendingOutbox is null)
            throw new InvalidDataException("The impact ledger must contain both receipt and outbox collections.");

        var receipts = new Dictionary<Guid, CombatImpactReceipt>();
        foreach (var receipt in record.CommittedImpacts)
        {
            if (receipt is null || receipt.ImpactId == Guid.Empty)
                throw new InvalidDataException("The impact ledger contains an invalid committed impact receipt.");
            if (receipt.RequestFingerprint is not null && string.IsNullOrWhiteSpace(receipt.RequestFingerprint))
                throw new InvalidDataException($"Impact receipt '{receipt.ImpactId}' has an empty fingerprint.");
            if (!receipts.TryAdd(receipt.ImpactId,
                    new CombatImpactReceipt(receipt.ImpactId, receipt.RequestFingerprint)))
                throw new InvalidDataException($"Duplicate committed impact receipt '{receipt.ImpactId}'.");
        }

        var pending = new List<CombatImpactOutboxEntry>(record.PendingOutbox.Length);
        var pendingIds = new HashSet<Guid>();
        foreach (var entry in record.PendingOutbox)
        {
            if (entry is null || entry.ImpactId == Guid.Empty)
                throw new InvalidDataException("The impact ledger contains an invalid outbox identity.");
            if (!receipts.ContainsKey(entry.ImpactId))
                throw new InvalidDataException($"Outbox impact '{entry.ImpactId}' has no committed receipt.");
            if (entry.Resolution is null || entry.EligibilityUpdates is null)
                throw new InvalidDataException("The impact ledger contains an incomplete outbox entry.");
            if (!pendingIds.Add(entry.ImpactId))
                throw new InvalidDataException($"Duplicate pending outbox impact '{entry.ImpactId}'.");
            if (entry.EligibilityUpdates.Any(update => update is null || update.EntityId.IsEmpty) ||
                entry.EligibilityUpdates.Select(update => update.EntityId).Distinct().Count() != entry.EligibilityUpdates.Count)
                throw new InvalidDataException($"Outbox impact '{entry.ImpactId}' contains invalid or duplicate eligibility updates.");
            pending.Add(entry);
        }

        return new CombatImpactLedgerSnapshot(
            Array.AsReadOnly(receipts.Values.OrderBy(x => x.ImpactId).ToArray()),
            Array.AsReadOnly(pending.ToArray()));
    }

    private sealed class Exporter(ICombatImpactLedgerSnapshotSource source) : ISaveSectionExporter
    {
        public string SectionId => CombatImpactLedgerSaveSectionCodec.SectionId;
        public int SchemaVersion => CurrentSchemaVersion;

        public ValueTask<JsonElement> ExportAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var record = new LedgerRecord(
                source.GetCommittedImpactReceipts()
                    .OrderBy(x => x.ImpactId)
                    .Select(x => new ReceiptRecord(x.ImpactId, x.RequestFingerprint))
                    .ToArray(),
                source.GetPendingImpactOutbox().ToArray());
            return ValueTask.FromResult(JsonSerializer.SerializeToElement(record, JsonOptions));
        }
    }

    private sealed class EntityIdJsonConverter : JsonConverter<EntityId>
    {
        public override EntityId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(reader.GetGuid());

        public override void Write(Utf8JsonWriter writer, EntityId value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }

    private sealed record LedgerRecord(ReceiptRecord[] CommittedImpacts, CombatImpactOutboxEntry[] PendingOutbox);
    private sealed record ReceiptRecord(Guid ImpactId, string? RequestFingerprint);
}

public sealed record CombatImpactLedgerSnapshot(
    IReadOnlyList<CombatImpactReceipt> CommittedImpacts,
    IReadOnlyList<CombatImpactOutboxEntry> PendingOutbox);
