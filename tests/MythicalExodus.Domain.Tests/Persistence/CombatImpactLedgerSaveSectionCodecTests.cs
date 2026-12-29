using System.Text.Json;
using System.Text.Json.Nodes;
using MythicalExodus.Application.Combat;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class CombatImpactLedgerSaveSectionCodecTests
{
    [Fact]
    public async Task ExportAndRead_PreservesCommittedReceiptsIncludingLegacyReceiptWithoutFingerprint()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var source = new TestSource(
            [
                new CombatImpactReceipt(firstId, "A1B2"),
                new CombatImpactReceipt(secondId, null)
            ],
            []);

        var exporter = CombatImpactLedgerSaveSectionCodec.CreateExporter(source);
        var payload = await exporter.ExportAsync();
        var section = new SaveSectionData(exporter.SectionId, exporter.SchemaVersion, payload);

        var snapshot = CombatImpactLedgerSaveSectionCodec.Read(section);

        Assert.Equal(2, snapshot.CommittedImpacts.Count);
        Assert.Equal("A1B2", snapshot.CommittedImpacts.Single(x => x.ImpactId == firstId).RequestFingerprint);
        Assert.Null(snapshot.CommittedImpacts.Single(x => x.ImpactId == secondId).RequestFingerprint);
        Assert.Empty(snapshot.PendingOutbox);
        Assert.Equal("combat.impact-ledger", section.SectionId);
        Assert.Equal(1, section.SchemaVersion);
    }

    [Fact]
    public void Read_RejectsOutboxEntryWithoutCommittedReceipt()
    {
        using var document = JsonDocument.Parse("""
        {
          "CommittedImpacts": [],
          "PendingOutbox": [
            {
              "ImpactId": "11111111-1111-1111-1111-111111111111",
              "Resolution": null,
              "EligibilityUpdates": []
            }
          ]
        }
        """);
        var section = new SaveSectionData(
            CombatImpactLedgerSaveSectionCodec.SectionId,
            CombatImpactLedgerSaveSectionCodec.CurrentSchemaVersion,
            document.RootElement);

        Assert.Throws<InvalidDataException>(() => CombatImpactLedgerSaveSectionCodec.Read(section));
    }

    [Fact]
    public async Task Read_RejectsDuplicateCommittedReceipt()
    {
        var id = Guid.NewGuid();
        var source = new TestSource([new CombatImpactReceipt(id, "A1B2")], []);
        var exporter = CombatImpactLedgerSaveSectionCodec.CreateExporter(source);
        var payload = await exporter.ExportAsync();
        var root = JsonNode.Parse(payload.GetRawText())!;
        var receipts = root["CommittedImpacts"]!.AsArray();
        receipts.Add(receipts[0]!.DeepClone());
        var section = new SaveSectionData(
            CombatImpactLedgerSaveSectionCodec.SectionId,
            CombatImpactLedgerSaveSectionCodec.CurrentSchemaVersion,
            JsonSerializer.SerializeToElement(root));

        Assert.Throws<InvalidDataException>(() => CombatImpactLedgerSaveSectionCodec.Read(section));
    }

    private sealed class TestSource(
        IReadOnlyList<CombatImpactReceipt> receipts,
        IReadOnlyList<CombatImpactOutboxEntry> pending) : ICombatImpactLedgerSnapshotSource
    {
        public IReadOnlyList<CombatImpactReceipt> GetCommittedImpactReceipts() => receipts;
        public IReadOnlyList<CombatImpactOutboxEntry> GetPendingImpactOutbox() => pending;
    }
}
