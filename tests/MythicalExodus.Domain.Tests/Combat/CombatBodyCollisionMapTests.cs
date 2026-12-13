using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatBodyCollisionMapTests
{

    [Fact]
    public void Shape_broad_phase_is_conservative_and_never_confirms_contact()
    {
        var capsule = new CombatCapsule(
            new CombatVector3(0m, 0m, -2m), new CombatVector3(0m, 0m, 2m), 0.1m);
        var intersecting = new CombatSphere(new CombatVector3(0.15m, 0m, 0m), 0.1m);
        var distant = new CombatSphere(new CombatVector3(3m, 0m, 0m), 0.1m);

        Assert.True(CombatSpatialMap.MayOverlap(capsule, intersecting));
        Assert.True(CombatGeometryQuery.Intersects(capsule, intersecting));
        Assert.False(CombatSpatialMap.MayOverlap(capsule, distant));
        Assert.False(CombatGeometryQuery.Intersects(capsule, distant));
    }

    [Fact]
    public void Body_map_transforms_named_zones_and_preserves_identifiers()
    {
        var map = new CombatBodyCollisionMap([
            new CombatBodyCollisionZone("left-forearm", new CombatLocalCapsule(
                new CombatVector3(-0.5m, 0m, 0m),
                new CombatVector3(-0.5m, 0.5m, 0m), 0.1m))
        ]);
        var state = new CombatantSpatialState(
            EntityId.New(), new CombatVector3(10m, 2m, 20m),
            new CombatFacing(1m, 0m), CombatVector3.Zero);

        var zone = Assert.Single(map.ToWorldZones(state));
        Assert.Equal("left-forearm", zone.Id);
        var capsule = Assert.IsType<CombatCapsule>(zone.Shape);
        Assert.Equal(new CombatVector3(10m, 2m, 20.5m), capsule.Start);
        Assert.Equal(new CombatVector3(10m, 2.5m, 20.5m), capsule.End);
    }

    [Fact]
    public void Body_map_rejects_duplicate_zone_identifiers()
    {
        Assert.Throws<ArgumentException>(() => new CombatBodyCollisionMap([
            new CombatBodyCollisionZone("torso", new CombatLocalSphere(CombatVector3.Zero, 0.2m)),
            new CombatBodyCollisionZone("torso", new CombatLocalSphere(new CombatVector3(0m, 1m, 0m), 0.2m))
        ]));
    }

    [Fact]
    public void Spatial_map_returns_only_conservative_nearby_pairs_in_stable_order()
    {
        var first = EntityId.New();
        var second = EntityId.New();
        var distant = EntityId.New();
        var map = new CombatBodyCollisionMap([
            new CombatBodyCollisionZone("core", new CombatLocalSphere(CombatVector3.Zero, 0.5m))
        ]);
        var spatialMap = new CombatSpatialMap();
        spatialMap.Register(first, map, State(first, 0m));
        spatialMap.Register(second, map, State(second, 0.9m));
        spatialMap.Register(distant, map, State(distant, 10m));

        var candidate = Assert.Single(spatialMap.FindPotentialContacts());
        var actual = new[] { candidate.First, candidate.Second }
            .OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray();
        var expected = new[] { first, second }
            .OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray();
        Assert.Equal(expected, actual);
        Assert.True(spatialMap.Remove(distant));
        Assert.Equal(2, spatialMap.Count);
    }


    [Fact]
    public void Sweep_and_prune_broad_phase_keeps_overlaps_and_discards_separated_bounds()
    {
        var first = EntityId.New();
        var second = EntityId.New();
        var third = EntityId.New();
        var fourth = EntityId.New();
        var unitBody = new CombatBodyCollisionMap([
            new CombatBodyCollisionZone("core", new CombatLocalSphere(CombatVector3.Zero, 0.5m))
        ]);
        var emptyBody = new CombatBodyCollisionMap([]);
        var spatialMap = new CombatSpatialMap();
        spatialMap.Register(first, unitBody, State(first, 0m));
        spatialMap.Register(second, unitBody, State(second, 0.9m));
        spatialMap.Register(third, unitBody, State(third, 10m));

        var candidates = spatialMap.FindPotentialContacts();
        var candidate = Assert.Single(candidates);
        var actual = new[] { candidate.First, candidate.Second }
            .OrderBy(id => id.ToString(), StringComparer.Ordinal)
            .ToArray();
        var expected = new[] { first, second }
            .OrderBy(id => id.ToString(), StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(expected, actual);

        spatialMap.Register(fourth, emptyBody, State(fourth, 0m));
        Assert.Equal(candidates, spatialMap.FindPotentialContacts());
    }

    [Fact]
    public void Named_contact_detector_returns_the_zone_that_really_intersects()
    {
        var attacker = EntityId.New();
        var defender = EntityId.New();
        var timeline = new CombatActionTimelineDefinition(
            new ActionId("test.named-zone-contact"), 2, 0,
            [new CombatActionTickWindow(0, 1)], activePhaseStartsAtTick: 0);
        var action = new CombatScheduledActionSnapshot(
            71, attacker, CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(timeline, 0), new CombatActionConcurrencyProfile());
        var weapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalSphere(CombatVector3.Zero, 0.2m))
        ], 1, 0.08m);
        var pose = new CombatWeaponPose(
            CombatVector3.Zero,
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m),
            new CombatVector3(0m, 0m, 1m));
        var body = new CombatBodyCollisionMap([
            new CombatBodyCollisionZone("left-forearm",
                new CombatLocalSphere(CombatVector3.Zero, 0.2m)),
            new CombatBodyCollisionZone("torso",
                new CombatLocalSphere(new CombatVector3(0m, 0m, 2m), 0.2m))
        ]);

        var contact = Assert.Single(CombatNamedBodyContactDetector.FindContacts(
            action, weapon, pose, State(attacker, 0m), body, State(defender, 0m)));

        Assert.Equal("blade", contact.WeaponPartId);
        Assert.Equal("left-forearm", contact.DefenderZoneId);
        Assert.Equal(71, contact.ActionInstanceId);
    }



    [Fact]
    public void Swept_named_contact_detects_a_body_zone_between_tick_endpoints()
    {
        var attacker = EntityId.New();
        var defender = EntityId.New();
        var timeline = new CombatActionTimelineDefinition(
            new ActionId("test.named-zone-swept-contact"), 3, 0,
            [new CombatActionTickWindow(0, 2)], activePhaseStartsAtTick: 0);
        var action = new CombatScheduledActionSnapshot(
            72, attacker, CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(timeline, 0).AdvanceTo(1),
            new CombatActionConcurrencyProfile());
        var weapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade", new CombatLocalSphere(CombatVector3.Zero, 0.1m))
        ], 4, 0.08m);
        var pose = new CombatWeaponPose(
            CombatVector3.Zero,
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m),
            new CombatVector3(0m, 0m, 1m));
        var body = new CombatBodyCollisionMap([
            new CombatBodyCollisionZone("torso", new CombatLocalSphere(CombatVector3.Zero, 0.1m))
        ]);
        var previousAttacker = State(attacker, -1m);
        var currentAttacker = State(attacker, 1m);
        var defenderState = State(defender, 0m);

        var contact = Assert.Single(CombatNamedBodyContactDetector.FindSweptContacts(
            action, weapon, pose, pose,
            previousAttacker, currentAttacker,
            body, defenderState, defenderState));

        Assert.Equal("torso", contact.DefenderZoneId);
        Assert.Equal("blade", contact.WeaponPartId);
        Assert.Equal(72, contact.ActionInstanceId);
        Assert.InRange(contact.Manifold.PenetrationDepth, 0m, 0.2m);
    }


    [Fact]
    public void One_weapon_sweep_can_report_multiple_actual_body_zones()
    {
        var attacker = EntityId.New();
        var defender = EntityId.New();
        var timeline = new CombatActionTimelineDefinition(
            new ActionId("test.multiple-body-zones"), 3, 0,
            [new CombatActionTickWindow(0, 2)], activePhaseStartsAtTick: 0);
        var action = new CombatScheduledActionSnapshot(
            73, attacker, CombatScheduledActionKind.Offensive,
            CombatActionExecution.Start(timeline, 0).AdvanceTo(1),
            new CombatActionConcurrencyProfile());
        var weapon = new CombatWeaponCollisionProfile([
            new CombatWeaponCollisionPart("blade",
                new CombatLocalSphere(new CombatVector3(0m, 0m, 0.5m), 0.15m))
        ], 4, 0.08m);
        var pose = new CombatWeaponPose(
            CombatVector3.Zero,
            new CombatVector3(1m, 0m, 0m),
            new CombatVector3(0m, 1m, 0m),
            new CombatVector3(0m, 0m, 1m));
        var body = new CombatBodyCollisionMap([
            new CombatBodyCollisionZone("torso", new CombatLocalSphere(CombatVector3.Zero, 0.4m)),
            new CombatBodyCollisionZone("upper-arm", new CombatLocalSphere(
                new CombatVector3(0.1m, 0m, 0m), 0.4m))
        ]);
        var attackerState = State(attacker, 0m);
        var defenderState = State(defender, 0m);

        var contacts = CombatNamedBodyContactDetector.FindSweptContacts(
            action, weapon, pose, pose, attackerState, attackerState,
            body, defenderState, defenderState);

        Assert.Equal(2, contacts.Count);
        Assert.Equal(new[] { "torso", "upper-arm" }, contacts.Select(contact => contact.DefenderZoneId));
    }

    [Fact]
    public void Contact_manifold_reports_point_normal_and_penetration()
    {
        var first = new CombatSphere(CombatVector3.Zero, 1m);
        var second = new CombatSphere(new CombatVector3(1.5m, 0m, 0m), 1m);

        var manifold = CombatContactManifoldCalculator.Calculate(first, second);

        Assert.Equal(new CombatVector3(0.75m, 0m, 0m), manifold.Point);
        Assert.Equal(new CombatVector3(1m, 0m, 0m), manifold.Normal);
        Assert.Equal(0.5m, manifold.PenetrationDepth);
        Assert.Equal(1.5m, manifold.CenterlineDistance);
    }

    [Fact]
    public void Contact_manifold_handles_capsules_and_undefined_coincident_normal()
    {
        var first = new CombatCapsule(
            new CombatVector3(0m, 0m, -1m), new CombatVector3(0m, 0m, 1m), 0.5m);
        var second = new CombatSphere(CombatVector3.Zero, 0.25m);

        var manifold = CombatContactManifoldCalculator.Calculate(first, second);

        Assert.Null(manifold.Normal);
        Assert.Equal(0m, manifold.CenterlineDistance);
        Assert.Equal(0.75m, manifold.PenetrationDepth);
    }

    private static CombatantSpatialState State(EntityId id, decimal x) =>
        new(id, new CombatVector3(x, 0m, 0m), CombatFacing.Forward, CombatVector3.Zero);
}
