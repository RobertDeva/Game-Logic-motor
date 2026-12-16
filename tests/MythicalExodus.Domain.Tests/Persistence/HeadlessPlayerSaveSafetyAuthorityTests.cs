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
}
