using System.Text.Json;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Infrastructure.Persistence;
using Xunit;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class SqliteCombatTemporalStateStoreTests
{
    [Fact]
    public void ReopensTheSameSlotWithItsCommittedState()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");

        var store = new SqliteCombatTemporalStateStore(databasePath, "campaign-a");
        store.ConfigureTickRate(60m);
        store.SetCurrentInstant(new SimulationInstant(42));

        var reopened = new SqliteCombatTemporalStateStore(databasePath, "campaign-a");

        Assert.Equal(60m, reopened.TicksPerSecond);
        Assert.Equal(new SimulationInstant(42), reopened.CurrentInstant);
    }

    [Fact]
    public void KeepsSaveSlotsIndependentWithinOneDatabase()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");

        var first = new SqliteCombatTemporalStateStore(databasePath, "slot-a");
        first.ConfigureTickRate(60m);
        first.SetCurrentInstant(new SimulationInstant(100));

        var second = new SqliteCombatTemporalStateStore(databasePath, "slot-b");
        second.ConfigureTickRate(30m);
        second.SetCurrentInstant(new SimulationInstant(25));

        var reopenedFirst = new SqliteCombatTemporalStateStore(databasePath, "slot-a");
        var reopenedSecond = new SqliteCombatTemporalStateStore(databasePath, "slot-b");

        Assert.Equal(60m, reopenedFirst.TicksPerSecond);
        Assert.Equal(new SimulationInstant(100), reopenedFirst.CurrentInstant);
        Assert.Equal(30m, reopenedSecond.TicksPerSecond);
        Assert.Equal(new SimulationInstant(25), reopenedSecond.CurrentInstant);
    }

    [Fact]
    public void ImportsLegacyJsonOnlyAfterItCanBeDeserializedAndKeepsOriginalFile()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");
        var legacyPath = Path.Combine(directory.Path, "legacy-save.json");
        File.WriteAllText(legacyPath,
            """{"SchemaVersion":8,"CurrentTick":17,"TicksPerSecond":60,"Combatants":[]}""");

        var imported = new SqliteCombatTemporalStateStore(databasePath, "default", legacyPath);

        Assert.Equal(new SimulationInstant(17), imported.CurrentInstant);
        Assert.Equal(60m, imported.TicksPerSecond);
        Assert.True(File.Exists(legacyPath));

        imported.SetCurrentInstant(new SimulationInstant(18));
        var reopened = new SqliteCombatTemporalStateStore(databasePath, "default");

        Assert.Equal(new SimulationInstant(18), reopened.CurrentInstant);
    }

    [Fact]
    public void InvalidLegacyJsonDoesNotCreateAPartiallyImportedSlot()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");
        var legacyPath = Path.Combine(directory.Path, "legacy-save.json");
        File.WriteAllText(legacyPath, "{ invalid json");

        Assert.Throws<JsonException>(() =>
            new SqliteCombatTemporalStateStore(databasePath, "default", legacyPath));

        File.WriteAllText(legacyPath,
            """{"SchemaVersion":8,"CurrentTick":9,"TicksPerSecond":60,"Combatants":[]}""");
        var recovered = new SqliteCombatTemporalStateStore(databasePath, "default", legacyPath);

        Assert.Equal(new SimulationInstant(9), recovered.CurrentInstant);
    }

    [Fact]
    public void RejectsWritesFromAStaleRuntimeInstance()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");

        var first = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        first.ConfigureTickRate(60m);
        var stale = new SqliteCombatTemporalStateStore(databasePath, "campaign");

        first.SetCurrentInstant(new SimulationInstant(1));

        Assert.Throws<InvalidOperationException>(() =>
            stale.SetCurrentInstant(new SimulationInstant(2)));

        var reopened = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        Assert.Equal(new SimulationInstant(1), reopened.CurrentInstant);
    }

    [Fact]
    public void RejectsInvalidSlotIdentifiers()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");

        Assert.Throws<ArgumentException>(() =>
            new SqliteCombatTemporalStateStore(databasePath, " slot "));
    }

    [Fact]
    public void KeepsTheLastSafeSnapshotDuringCombatAndCommitsOnlyAfterCompletion()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");

        var store = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        store.ConfigureTickRate(60m);
        store.SetCurrentInstant(new SimulationInstant(10));
        store.BeginCombat();
        store.SetCurrentInstant(new SimulationInstant(99));
        store.SaveRuntimeCheckpoint("""{"combat":"in-progress"}""");

        var interrupted = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        Assert.Equal(new SimulationInstant(10), interrupted.CurrentInstant);
        Assert.Null(interrupted.LoadRuntimeCheckpoint());

        store.CompleteCombat();

        var completed = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        Assert.Equal(new SimulationInstant(99), completed.CurrentInstant);
        Assert.Equal("""{"combat":"in-progress"}""", completed.LoadRuntimeCheckpoint());
        Assert.False(store.IsCombatInProgress);
    }

    [Fact]
    public void AStaleJsonStoreCannotOverwriteTheCompletedSafeSnapshot()
    {
        using var directory = new TemporaryDirectory();
        var savePath = Path.Combine(directory.Path, "save.json");

        var active = new JsonCombatTemporalStateStore(savePath);
        active.SetCurrentInstant(new SimulationInstant(10));
        active.BeginCombat();
        active.SetCurrentInstant(new SimulationInstant(99));

        var stale = new JsonCombatTemporalStateStore(savePath);
        active.CompleteCombat();

        Assert.Throws<InvalidOperationException>(() => stale.SaveAtRest());

        var reopened = new JsonCombatTemporalStateStore(savePath);
        Assert.Equal(new SimulationInstant(99), reopened.CurrentInstant);
    }

    [Fact]
    public void ASecondStoreCannotCommitWhileAnotherInstanceOwnsTheCombatLease()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");

        var active = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        active.ConfigureTickRate(60m);
        active.SetCurrentInstant(new SimulationInstant(10));
        active.BeginCombat();
        active.SetCurrentInstant(new SimulationInstant(99));

        var concurrent = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        Assert.Throws<InvalidOperationException>(() => concurrent.SaveAtRest());

        active.CompleteCombat();

        var reopened = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        Assert.Equal(new SimulationInstant(99), reopened.CurrentInstant);
    }

    [Fact]
    public void JsonStoresShareTheSameExclusiveCombatLease()
    {
        using var directory = new TemporaryDirectory();
        var savePath = Path.Combine(directory.Path, "save.json");

        var active = new JsonCombatTemporalStateStore(savePath);
        active.SetCurrentInstant(new SimulationInstant(10));
        active.BeginCombat();
        active.SetCurrentInstant(new SimulationInstant(99));

        var concurrent = new JsonCombatTemporalStateStore(savePath);
        Assert.Throws<InvalidOperationException>(() => concurrent.SaveAtRest());

        active.CompleteCombat();

        var reopened = new JsonCombatTemporalStateStore(savePath);
        Assert.Equal(new SimulationInstant(99), reopened.CurrentInstant);
    }

    [Fact]
    public void RejectsRestSaveWhileCombatIsInProgress()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");

        var store = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        store.ConfigureTickRate(60m);
        store.BeginCombat();

        Assert.Throws<InvalidOperationException>(() => store.SaveAtRest());
        Assert.Throws<InvalidOperationException>(() => store.BeginCombat());
    }

    [Fact]
    public void AllowsRestSaveOutsideCombat()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "saves.sqlite3");

        var store = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        store.ConfigureTickRate(60m);
        store.SetCurrentInstant(new SimulationInstant(25));
        store.SaveAtRest();

        var reopened = new SqliteCombatTemporalStateStore(databasePath, "campaign");
        Assert.Equal(new SimulationInstant(25), reopened.CurrentInstant);
        Assert.False(reopened.IsCombatInProgress);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "MythicalExodus-SqliteTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            SqliteConnectionClearPool();
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }

        private static void SqliteConnectionClearPool()
        {
            // Connections are disposed by each storage operation before test cleanup.
        }
    }
}
