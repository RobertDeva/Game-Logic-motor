using MythicalExodus.Headless.Persistence;

namespace MythicalExodus.Domain.Tests.Persistence;

public sealed class HeadlessPlayerSaveSafetyAuthorityTests
{
    [Fact]
    public void CombatCompletion_RequiresResolvedEncounterAndCommittedWorldMutations()
    {
        var world = new TestWorldState { IsEncounterResolved = false };
        var authority = new HeadlessPlayerSaveSafetyAuthority(() => true, world);

        Assert.False(authority.EvaluateCombatCompletion().IsAuthorized);

        world.IsEncounterResolved = true;
        world.HasPendingWorldMutations = true;
        Assert.False(authority.EvaluateCombatCompletion().IsAuthorized);

        world.HasPendingWorldMutations = false;
        Assert.True(authority.EvaluateCombatCompletion().IsAuthorized);
    }

    [Fact]
    public void RestSave_RequiresNoCombatSafeRestAndStableResolvedWorld()
    {
        var inCombat = true;
        var world = new TestWorldState
        {
            IsEncounterResolved = true,
            IsPlayerAtSafeRestPoint = true
        };
        var authority = new HeadlessPlayerSaveSafetyAuthority(() => inCombat, world);

        Assert.False(authority.EvaluateRestSave().IsAuthorized);
        inCombat = false;
        Assert.True(authority.EvaluateRestSave().IsAuthorized);

        world.IsPlayerAtSafeRestPoint = false;
        Assert.False(authority.EvaluateRestSave().IsAuthorized);
    }

    private sealed class TestWorldState : IHeadlessPlayerSaveSafetyState
    {
        public bool IsEncounterResolved { get; set; }
        public bool IsPlayerAtSafeRestPoint { get; set; }
        public bool HasPendingWorldMutations { get; set; }
        public string? UnsafeReason { get; set; }
    }
    [Fact]
    public void RuntimeFactory_BindsWorldSafetyAuthorityAndKeepsCombatActiveWhenDenied()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mythical-exodus-save-safety-{Guid.NewGuid():N}.json");
        var world = new TestWorldState { IsEncounterResolved = false };
        try
        {
            using var runtime = MythicalExodus.Headless.Combat.HeadlessCombatRuntime.CreateWithWorldSafety(
                path, 60m, world);
            runtime.BeginCombat();

            Assert.Throws<InvalidOperationException>(() => runtime.CompleteCombat());
            Assert.True(runtime.IsCombatInProgress);

            world.IsEncounterResolved = true;
            runtime.CompleteCombat();
            Assert.False(runtime.IsCombatInProgress);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".lock")) File.Delete(path + ".lock");
        }
    }

}
