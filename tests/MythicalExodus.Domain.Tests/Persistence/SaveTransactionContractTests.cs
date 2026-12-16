using System.Text.Json;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class SaveTransactionContractTests
{
    [Fact]
    public void Transaction_CopiesPayloadAndOrdersSectionsDeterministically()
    {
        using var source = JsonDocument.Parse("""{"level":12}""");
        var sections = new[]
        {
            new SaveSectionData("world", 1, source.RootElement),
            new SaveSectionData("player", 2, source.RootElement)
        };

        var transaction = new SaveTransaction(
            new SaveSlotId("slot-01"),
            "MythicalExodus",
            "save-01",
            1,
            DateTimeOffset.Parse("2026-12-16T12:00:00-04:00"),
            3,
            sections);

        Assert.Equal("player", transaction.Sections[0].SectionId);
        Assert.Equal("world", transaction.Sections[1].SectionId);
        Assert.Equal(12, transaction.Sections[0].Payload.GetProperty("level").GetInt32());
        Assert.Equal(TimeSpan.Zero, transaction.SavedAtUtc.Offset);
    }

    [Fact]
    public void Transaction_RejectsDuplicateSectionIdentifiers()
    {
        using var document = JsonDocument.Parse("{}");
        var section = new SaveSectionData("player", 1, document.RootElement);

        Assert.Throws<ArgumentException>(() => new SaveTransaction(
            new SaveSlotId("slot-01"),
            "MythicalExodus",
            "save-01",
            1,
            DateTimeOffset.UtcNow,
            null,
            new[] { section, section }));
    }

    [Fact]
    public void Transaction_RejectsNegativeExpectedRevision()
    {
        using var document = JsonDocument.Parse("{}");

        Assert.Throws<ArgumentOutOfRangeException>(() => new SaveTransaction(
            new SaveSlotId("slot-01"),
            "MythicalExodus",
            "save-01",
            1,
            DateTimeOffset.UtcNow,
            -1,
            new[] { new SaveSectionData("player", 1, document.RootElement) }));
    }

    [Fact]
    public void Section_RejectsUndefinedJsonPayload()
    {
        Assert.Throws<ArgumentException>(() => new SaveSectionData(
            "player",
            1,
            default));
    }

    [Fact]
    public void Transaction_RejectsDefaultSlotIdentifier()
    {
        using var document = JsonDocument.Parse("{}");

        Assert.Throws<ArgumentException>(() => new SaveTransaction(
            default,
            "MythicalExodus",
            "save-01",
            1,
            DateTimeOffset.UtcNow,
            null,
            new[] { new SaveSectionData("player", 1, document.RootElement) }));
    }
    [Fact]
    public async Task ExportRegistry_CollectsSectionsInDeterministicOrder()
    {
        using var worldPayload = JsonDocument.Parse("""{"region":"north"}""");
        using var playerPayload = JsonDocument.Parse("""{"level":4}""");
        var registry = new SaveSectionExportRegistry(new ISaveSectionExporter[]
        {
            new TestSaveSectionExporter("world", 1, worldPayload.RootElement),
            new TestSaveSectionExporter("player", 2, playerPayload.RootElement)
        });

        var sections = await registry.ExportAllAsync();

        Assert.Equal(new[] { "player", "world" }, sections.Select(section => section.SectionId));
        Assert.Equal(2, sections[0].SchemaVersion);
        Assert.Equal(4, sections[0].Payload.GetProperty("level").GetInt32());
    }

    [Fact]
    public void ExportRegistry_RejectsDuplicateSectionOwners()
    {
        using var payload = JsonDocument.Parse("{}");
        Assert.Throws<ArgumentException>(() => new SaveSectionExportRegistry(new ISaveSectionExporter[]
        {
            new TestSaveSectionExporter("player", 1, payload.RootElement),
            new TestSaveSectionExporter("player", 1, payload.RootElement)
        }));
    }

    [Fact]
    public async Task ExportRegistry_RejectsUndefinedPayload()
    {
        var registry = new SaveSectionExportRegistry(new[]
        {
            new TestSaveSectionExporter("player", 1, default)
        });

        await Assert.ThrowsAsync<InvalidDataException>(async () => await registry.ExportAllAsync());
    }

    private sealed class TestSaveSectionExporter(
        string sectionId,
        int schemaVersion,
        JsonElement payload) : ISaveSectionExporter
    {
        public string SectionId { get; } = sectionId;
        public int SchemaVersion { get; } = schemaVersion;
        public ValueTask<JsonElement> ExportAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(payload);
        }
    }

}
