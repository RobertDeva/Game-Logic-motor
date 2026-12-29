using MythicalExodus.Application.Persistence;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Infrastructure.Persistence;
using MythicalExodus.Headless.Combat;
using MythicalExodus.SaveSystem.Contracts;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class JsonFileSaveCombatLeaseTests
{
    [Fact]
    public void ActiveCombatLeaseBlocksAnotherRuntimeFromStartingCombatOrSavingAtRest()
    {
        using var directory = new TemporaryDirectory();
        var authority = new AllowSaveAuthority();
        using var first = ModularPlayerSaveRuntimeFactory.Open(directory.Path, "shared-slot", authority);
        using var second = ModularPlayerSaveRuntimeFactory.Open(directory.Path, "shared-slot", authority);

        first.BeginCombat();

        Assert.Throws<InvalidOperationException>(second.BeginCombat);
        Assert.Throws<InvalidOperationException>(second.SaveAtRest);

        first.CompleteCombat();

        using var refreshed = ModularPlayerSaveRuntimeFactory.Open(directory.Path, "shared-slot", authority);
        refreshed.BeginCombat();
        refreshed.CompleteCombat();
    }

    [Fact]
    public void DisposingAnInterruptedRuntimeReleasesItsProcessWideCombatLease()
    {
        using var directory = new TemporaryDirectory();
        var authority = new AllowSaveAuthority();
        var interrupted = ModularPlayerSaveRuntimeFactory.Open(directory.Path, "interrupted-slot", authority);
        interrupted.BeginCombat();

        interrupted.Dispose();

        using var resumed = ModularPlayerSaveRuntimeFactory.Open(directory.Path, "interrupted-slot", authority);
        resumed.BeginCombat();
        resumed.CompleteCombat();
    }

    [Fact]
    public async Task EmptySlotImportSessionCannotOverwriteAConcurrentFirstCommit()
    {
        using var directory = new TemporaryDirectory();
        var slot = new SaveSlotId("import-race");
        var authority = new AllowSaveAuthority();
        var importSession = new JsonPlayerSaveStateStore(
            new JsonFileSaveTransactionStore(directory.Path), slot, authority, requireEmptySlot: true);
        var competingSession = new JsonPlayerSaveStateStore(
            new JsonFileSaveTransactionStore(directory.Path), slot, authority);
        var competingCharacter = CreateCharacter();
        var importCharacter = CreateCharacter();

        competingSession.Save(competingCharacter);
        competingSession.SaveAtRest();
        importSession.Save(importCharacter);

        Assert.Throws<InvalidOperationException>(importSession.SaveAtRest);

        var snapshot = await new PlayerSaveSnapshotLoader(new JsonFileSaveTransactionStore(directory.Path))
            .LoadAsync(slot);
        Assert.NotNull(snapshot);
        Assert.Equal(competingCharacter.Id, Assert.Single(snapshot.Characters).Id);
        Assert.DoesNotContain(snapshot.Characters, character => character.Id == importCharacter.Id);
    }

    [Fact]
    public void HeadlessRuntimeCharacterRepositoryRejectsDirectProfileWrites()
    {
        using var directory = new TemporaryDirectory();
        using var runtime = HeadlessCombatRuntime.CreateModularWithWorldSafety(
            directory.Path, "readonly-character-slot", 60m, new SafeWorldState());
        var character = CreateCharacter();
        var created = runtime.CreatePlayerCharacter(character.Id, character.Class, initialSoulBalance: 0);
        Assert.True(created.IsSuccess);
        var changed = PlayerCharacter.Restore(
            character.Id, character.Class, character.InitialAttributes,
            character.Attributes.Increase(CharacterAttribute.Strength));

        Assert.Throws<InvalidOperationException>(() => runtime.PlayerCharacters.Save(changed));
        Assert.Equal(created.Value.Character, runtime.PlayerCharacters.Load(character.Id));
    }

    [Fact]
    public void RequireEmptySlotRejectsAnAlreadyExistingTarget()
    {
        using var directory = new TemporaryDirectory();
        var slot = new SaveSlotId("already-created");
        var authority = new AllowSaveAuthority();
        var existing = new JsonPlayerSaveStateStore(new JsonFileSaveTransactionStore(directory.Path), slot, authority);
        existing.Save(CreateCharacter());
        existing.SaveAtRest();

        Assert.Throws<InvalidOperationException>(() =>
            new JsonPlayerSaveStateStore(
                new JsonFileSaveTransactionStore(directory.Path), slot, authority, requireEmptySlot: true));
    }

    private static PlayerCharacter CreateCharacter() =>
        new(EntityId.New(), PlayerClass.Warrior,
            PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));

    private sealed class SafeWorldState : MythicalExodus.Headless.Persistence.IHeadlessPlayerSaveSafetyState
    {
        public bool IsEncounterResolved => true;
        public bool IsPlayerAtSafeRestPoint => true;
        public bool HasPendingWorldMutations => false;
        public string? UnsafeReason => null;
    }

    private sealed class AllowSaveAuthority : IPlayerSaveSafetyAuthority
    {
        public PlayerSaveAuthorizationDecision EvaluateCombatCompletion() =>
            PlayerSaveAuthorizationDecision.Authorized();

        public PlayerSaveAuthorizationDecision EvaluateRestSave() =>
            PlayerSaveAuthorizationDecision.Authorized();
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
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
