using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatWeaponImpactLedgerTests
{
    [Fact]
    public void Prevents_more_than_one_weapon_impact_per_target_and_action_instance()
    {
        var ledger = new CombatWeaponImpactLedger();
        var targetA = EntityId.New();
        var targetB = EntityId.New();

        Assert.False(ledger.HasResolvedImpact(12, targetA));
        ledger.RecordImpact(12, targetA);

        Assert.True(ledger.HasResolvedImpact(12, targetA));
        Assert.False(ledger.HasResolvedImpact(12, targetB));
        Assert.False(ledger.HasResolvedImpact(13, targetA));
        Assert.Throws<InvalidOperationException>(() => ledger.RecordImpact(12, targetA));

        ledger.RecordImpact(12, targetB);
        Assert.True(ledger.HasResolvedImpact(12, targetB));
    }

    [Fact]
    public void Removes_entries_when_action_instance_is_no_longer_active()
    {
        var ledger = new CombatWeaponImpactLedger();
        var target = EntityId.New();
        ledger.RecordImpact(12, target);
        ledger.RecordImpact(13, target);

        ledger.RemoveInactiveActions(new HashSet<long> { 13 });

        Assert.False(ledger.HasResolvedImpact(12, target));
        Assert.True(ledger.HasResolvedImpact(13, target));
    }
}
