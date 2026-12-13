using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatContactRearmTrackerTests
{
    [Fact]
    public void Persistent_contact_does_not_rearm_until_approved_separation_is_reached()
    {
        var tracker = new CombatContactRearmTracker();
        var pair = new CombatContactPair(9, EntityId.New(), EntityId.New(), "blade", "torso");

        Assert.True(tracker.TryBeginContact(pair));
        Assert.False(tracker.TryBeginContact(pair));
        Assert.False(tracker.ObserveSeparation(pair, 0.079m));
        Assert.False(tracker.TryBeginContact(pair));
        Assert.True(tracker.ObserveSeparation(pair, 0.08m));
        Assert.True(tracker.TryBeginContact(pair));
        Assert.False(tracker.TryBeginContact(pair));
    }

    [Fact]
    public void Inactive_action_cleanup_removes_contact_history()
    {
        var tracker = new CombatContactRearmTracker();
        var pair = new CombatContactPair(9, EntityId.New(), EntityId.New(), "blade", "torso");
        Assert.True(tracker.TryBeginContact(pair));

        tracker.RemoveInactiveActions(new HashSet<long>());

        Assert.True(tracker.TryBeginContact(pair));
    }

    [Fact]
    public void Contact_pair_rejects_invalid_identity()
    {
        var attacker = EntityId.New();
        Assert.Throws<ArgumentException>(() =>
            new CombatContactPair(1, attacker, attacker, "blade", "torso"));
        Assert.Throws<ArgumentException>(() =>
            new CombatContactPair(1, attacker, EntityId.New(), " ", "torso"));
    }
}
