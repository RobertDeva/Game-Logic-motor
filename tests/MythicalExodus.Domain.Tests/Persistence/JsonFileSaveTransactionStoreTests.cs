using System.Text.Json;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.SaveSystem.Contracts;
using Xunit;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class JsonFileSaveTransactionStoreTests
{
    [Fact]
    public async Task CommitsAndLoadsACompleteVersionedSavSnapshot()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonFileSaveTransactionStore(directory.Path);
        var slot = new SaveSlotId("campaign-main");
        using var playerJson = JsonDocument.Parse("""{"level":17,"souls":250}""");
        using var worldJson = JsonDocument.Parse("""{"region":"north"}""");

        var transaction = new SaveTransaction(
            slot, "MythicalExodus", "save-001", 1, DateTimeOffset.UtcNow, null,
            [
                new SaveSectionData("player", 1, playerJson.RootElement),
                new SaveSectionData("world", 2, worldJson.RootElement)
            ]);

        var committed = await store.CommitAsync(transaction);
        var loaded = await store.LoadAsync(slot);

        Assert.Equal(SaveTransactionStatus.Committed, committed.Status);
        Assert.Equal(1, committed.NewRevision);
        Assert.NotNull(loaded);
        Assert.Equal(1, loaded.Revision);
        Assert.Equal(new[] { "player", "world" }, loaded.Sections.Select(section => section.SectionId));
        Assert.Equal(17, loaded.Sections[0].Payload.GetProperty("level").GetInt32());
        Assert.Equal(2, loaded.Sections[1].SchemaVersion);
    }

    [Fact]
    public async Task RevisionConflictLeavesThePreviousSnapshotUntouched()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonFileSaveTransactionStore(directory.Path);
        var slot = new SaveSlotId("campaign-main");
        using var firstPayload = JsonDocument.Parse("""{"level":1}""");
        using var secondPayload = JsonDocument.Parse("""{"level":2}""");

        var first = await store.CommitAsync(new SaveTransaction(
            slot, "MythicalExodus", "save-001", 1, DateTimeOffset.UtcNow, null,
            [new SaveSectionData("player", 1, firstPayload.RootElement)]));
        var stale = await store.CommitAsync(new SaveTransaction(
            slot, "MythicalExodus", "save-002", 1, DateTimeOffset.UtcNow, null,
            [new SaveSectionData("player", 1, secondPayload.RootElement)]));

        var loaded = await store.LoadAsync(slot);
        Assert.Equal(SaveTransactionStatus.Committed, first.Status);
        Assert.Equal(SaveTransactionStatus.RevisionConflict, stale.Status);
        Assert.Equal(1, stale.NewRevision);
        Assert.Equal(1, loaded!.Sections[0].Payload.GetProperty("level").GetInt32());
    }

    [Fact]
    public async Task RejectsAStaleRevisionAndAdvancesMonotonically()
    {
        using var directory = new TemporaryDirectory();
        var store = new JsonFileSaveTransactionStore(directory.Path);
        var slot = new SaveSlotId("campaign-main");
        using var payload = JsonDocument.Parse("""{"level":3}""");

        var first = await store.CommitAsync(new SaveTransaction(
            slot, "MythicalExodus", "save-001", 1, DateTimeOffset.UtcNow, null,
            [new SaveSectionData("player", 1, payload.RootElement)]));
        var second = await store.CommitAsync(new SaveTransaction(
            slot, "MythicalExodus", "save-002", 1, DateTimeOffset.UtcNow, 1,
            [new SaveSectionData("player", 1, payload.RootElement)]));
        var stale = await store.CommitAsync(new SaveTransaction(
            slot, "MythicalExodus", "save-003", 1, DateTimeOffset.UtcNow, 1,
            [new SaveSectionData("player", 1, payload.RootElement)]));

        Assert.Equal(1, first.NewRevision);
        Assert.Equal(2, second.NewRevision);
        Assert.Equal(SaveTransactionStatus.RevisionConflict, stale.Status);
        Assert.Equal(2, stale.NewRevision);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "MythicalExodus-SaveSystemTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
