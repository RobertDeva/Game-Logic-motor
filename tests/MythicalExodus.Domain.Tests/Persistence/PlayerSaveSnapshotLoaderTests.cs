using System.Text.Json;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class PlayerSaveSnapshotLoaderTests
{
    [Fact]
    public async Task Loader_RequiresAllPlayerOwnedSectionsBeforeReturningState()
    {
        using var payload = JsonDocument.Parse("[]");
        var store = new TestStore(new SaveSnapshot(
            new SaveSlotId("slot-01"), PlayerSaveSnapshotLoader.GameId, "save-01", 1, 1,
            DateTimeOffset.UtcNow,
            new[] { new SaveSectionData(PlayerSaveSectionCodec.CharacterSectionId, 1, payload.RootElement) }));

        var loader = new PlayerSaveSnapshotLoader(store);

        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await loader.LoadAsync(new SaveSlotId("slot-01")));
    }

    [Fact]
    public async Task Loader_AcceptsOlderSnapshotsWithoutOptionalSoulRewardReceiptSection()
    {
        using var payload = JsonDocument.Parse("[]");
        var snapshot = new SaveSnapshot(
            new SaveSlotId("slot-legacy-receipts"), PlayerSaveSnapshotLoader.GameId, "save-legacy", 1, 1,
            DateTimeOffset.UtcNow,
            new[]
            {
                new SaveSectionData(PlayerSaveSectionCodec.CharacterSectionId, 1, payload.RootElement),
                new SaveSectionData(PlayerSaveSectionCodec.SoulWalletSectionId, 1, payload.RootElement),
                new SaveSectionData(PlayerSaveSectionCodec.EnergySectionId, 1, payload.RootElement),
                new SaveSectionData(PlayerCombatSurvivalSectionCodec.SectionId, 1, payload.RootElement)
            });
        var loader = new PlayerSaveSnapshotLoader(new TestStore(snapshot));

        var restored = await loader.LoadAsync(new SaveSlotId("slot-legacy-receipts"));

        Assert.NotNull(restored);
        Assert.Empty(restored!.SoulRewardReceipts);
    }

    [Fact]
    public async Task Loader_RejectsTwoReceiptIdsForTheSameCanonicalRewardEvent()
    {
        using var empty = JsonDocument.Parse("[]");
        using var receipts = JsonDocument.Parse("""
        [
          { "ReceiptId": "10000000-0000-0000-0000-000000000001", "RewardEventId": "20000000-0000-0000-0000-000000000001", "PlayerId": "30000000-0000-0000-0000-000000000001", "Source": 1, "Amount": 50 },
          { "ReceiptId": "10000000-0000-0000-0000-000000000002", "RewardEventId": "20000000-0000-0000-0000-000000000001", "PlayerId": "30000000-0000-0000-0000-000000000001", "Source": 1, "Amount": 50 }
        ]
        """);
        var snapshot = new SaveSnapshot(
            new SaveSlotId("slot-duplicate-event"), PlayerSaveSnapshotLoader.GameId, "save-duplicate-event", 1, 1,
            DateTimeOffset.UtcNow,
            new[]
            {
                new SaveSectionData(PlayerSaveSectionCodec.CharacterSectionId, 1, empty.RootElement),
                new SaveSectionData(PlayerSaveSectionCodec.SoulWalletSectionId, 1, empty.RootElement),
                new SaveSectionData(PlayerSaveSectionCodec.EnergySectionId, 1, empty.RootElement),
                new SaveSectionData(PlayerCombatSurvivalSectionCodec.SectionId, 1, empty.RootElement),
                new SaveSectionData(PlayerSaveSectionCodec.SoulRewardReceiptsSectionId, 1, receipts.RootElement)
            });
        var loader = new PlayerSaveSnapshotLoader(new TestStore(snapshot));

        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await loader.LoadAsync(new SaveSlotId("slot-duplicate-event")));
    }

    [Fact]
    public async Task Loader_RejectsSnapshotForDifferentGame()
    {
        var store = new TestStore(new SaveSnapshot(
            new SaveSlotId("slot-01"), "OtherGame", "save-01", 1, 1,
            DateTimeOffset.UtcNow, Array.Empty<SaveSectionData>()));

        var loader = new PlayerSaveSnapshotLoader(store);

        await Assert.ThrowsAsync<InvalidDataException>(async () =>
            await loader.LoadAsync(new SaveSlotId("slot-01")));
    }

    private sealed class TestStore(SaveSnapshot snapshot) : ISaveTransactionStore
    {
        public ValueTask<SaveSnapshot?> LoadAsync(SaveSlotId slotId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult<SaveSnapshot?>(snapshot);
        }

        public ValueTask<SaveTransactionResult> CommitAsync(SaveTransaction transaction, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
