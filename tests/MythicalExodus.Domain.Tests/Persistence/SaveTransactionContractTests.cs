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

    [Fact]
    public async Task CommitCoordinator_UsesLoadedRevisionAndCommitsCompleteExport()
    {
        using var playerPayload = JsonDocument.Parse("""{"level":7}""");
        var store = new RecordingSaveTransactionStore(CreateSnapshot(revision: 4));
        var registry = new SaveSectionExportRegistry(new ISaveSectionExporter[]
        {
            new TestSaveSectionExporter("player", 1, playerPayload.RootElement),
            new TestSaveSectionExporter("world", 2, playerPayload.RootElement)
        });
        var coordinator = new SaveSlotCommitCoordinator(
            store,
            registry,
            () => DateTimeOffset.Parse("2026-12-16T12:00:00Z"));

        var result = await coordinator.CommitAsync(
            new SaveSlotId("slot-01"),
            "MythicalExodus",
            "save-01",
            1);

        Assert.True(result.IsCommitted);
        Assert.NotNull(store.LastTransaction);
        Assert.Equal(4L, store.LastTransaction!.ExpectedRevision);
        Assert.Equal(new[] { "player", "world" },
            store.LastTransaction.Sections.Select(section => section.SectionId));
    }

    [Fact]
    public async Task CommitCoordinator_PropagatesRevisionConflictWithoutRetrying()
    {
        using var payload = JsonDocument.Parse("{}");
        var store = new RecordingSaveTransactionStore(
            currentSnapshot: null,
            result: new SaveTransactionResult(SaveTransactionStatus.RevisionConflict, 1));
        var registry = new SaveSectionExportRegistry(new[]
        {
            new TestSaveSectionExporter("player", 1, payload.RootElement)
        });
        var coordinator = new SaveSlotCommitCoordinator(store, registry);

        var result = await coordinator.CommitAsync(
            new SaveSlotId("slot-01"),
            "MythicalExodus",
            "save-01",
            1);

        Assert.Equal(SaveTransactionStatus.RevisionConflict, result.Status);
        Assert.Null(store.LastTransaction!.ExpectedRevision);
        Assert.Equal(1, store.CommitCount);
    }

    private static SaveSnapshot CreateSnapshot(long revision)
    {
        using var payload = JsonDocument.Parse("{}");
        return new SaveSnapshot(
            new SaveSlotId("slot-01"),
            "MythicalExodus",
            "save-01",
            1,
            revision,
            DateTimeOffset.UtcNow,
            new[] { new SaveSectionData("player", 1, payload.RootElement) });
    }

    private sealed class RecordingSaveTransactionStore(
        SaveSnapshot? currentSnapshot,
        SaveTransactionResult? result = null) : ISaveTransactionStore
    {
        public SaveTransaction? LastTransaction { get; private set; }
        public int CommitCount { get; private set; }

        public ValueTask<SaveSnapshot?> LoadAsync(
            SaveSlotId slotId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(currentSnapshot);
        }

        public ValueTask<SaveTransactionResult> CommitAsync(
            SaveTransaction transaction,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastTransaction = transaction;
            CommitCount++;
            return ValueTask.FromResult(result ?? new SaveTransactionResult(
                SaveTransactionStatus.Committed,
                (transaction.ExpectedRevision ?? 0) + 1));
        }
    }

}
