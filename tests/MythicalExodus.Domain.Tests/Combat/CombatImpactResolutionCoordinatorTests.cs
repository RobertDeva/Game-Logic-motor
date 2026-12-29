using MythicalExodus.Application.Calculations;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatImpactResolutionCoordinatorTests
{
    private static readonly ImpactResonanceParameters ResonanceParameters =
        new(100m, 100m, 100m, 100m);

    private static CombatantImpactContext CreateCombatant(
        string id,
        CombatantRole role,
        decimal vitalityMaximum = 1_000m,
        decimal vitalityCurrent = 1_000m,
        decimal postureMaximum = 100m,
        decimal postureCurrent = 0m,
        decimal postureStability = 100m,
        decimal postureBreakResistance = 0m,
        decimal ruptureRating = 100m,
        decimal physicalDefense = 0m,
        decimal fireDefense = 0m,
        decimal physicalAbsorption = 0m,
        decimal fireAbsorption = 0m,
        decimal criticalMultiplier = 2m,
        decimal counterMultiplier = 1.5m,
        bool hasShield = false,
        decimal impactDebt = 0m) =>
        new(
            EntityId.New(),
            role,
            new CharacterAttributes(1, 1, 1, 1, 1, 1, 1, 1),
            new CombatantResourceState(
                new VitalityTrack([
                    new ResourcePool(new ResourceId($"{id}-vitality"), vitalityCurrent, vitalityMaximum)
                ]),
                new ResourcePool(new ResourceId($"{id}-posture"), postureCurrent, postureMaximum)),
            new DefenseStatisticsContract(
                new DerivedValue<DefensePointsUnit>(physicalDefense),
                new DerivedValue<DefensePointsUnit>(fireDefense),
                new DerivedValue<DefensePointsUnit>(0m),
                new DerivedValue<DefensePointsUnit>(0m),
                new DerivedValue<DefensePointsUnit>(0m),
                new DerivedValue<DefensePointsUnit>(0m),
                new DerivedValue<AbsorptionPercentUnit>(physicalAbsorption),
                new DerivedValue<AbsorptionPercentUnit>(fireAbsorption),
                new DerivedValue<AbsorptionPercentUnit>(0m),
                new DerivedValue<AbsorptionPercentUnit>(0m),
                new DerivedValue<AbsorptionPercentUnit>(0m),
                new DerivedValue<AbsorptionPercentUnit>(0m)),
            new PostureResonanceStatisticsContract(
                new DerivedValue<StructuralIndexUnit>(postureStability),
                new DerivedValue<ResistanceFractionUnit>(postureBreakResistance),
                new DerivedValue<RatingPointsUnit>(ruptureRating)),
            new OffensiveStatisticsContract(
                new DerivedValue<MultiplierUnit>(criticalMultiplier),
                new DerivedValue<MultiplierUnit>(counterMultiplier),
                new DerivedValue<MultiplierUnit>(1m)),
            hasShield,
            impactDebt: impactDebt,
            debtCapacity: 100m,
            debtDecayTimeSeconds: 2m);

    private static DamageResistanceProfile Profile(DamageTypeId type) =>
        new(type, 0m, 0m, 0m, 0m, 0m, 0.60m, 1m);

    private static OffensiveDamageComponentDefinition Component(string key, decimal power) =>
        new(key, power, []);

    private static CombatImpactResolutionCoordinator CreateCoordinator(CalculationCoordinator? coordinator = null) =>
        new(coordinator ?? new CalculationCoordinator());

    [Fact]
    public void Direct_mixed_damage_uses_derived_defense_and_converts_effective_vitality_loss_to_posture()
    {
        var attacker = CreateCombatant("player", CombatantRole.Player);
        var defender = CreateCombatant(
            "enemy", CombatantRole.Enemy,
            physicalDefense: 10m,
            fireDefense: 5m,
            physicalAbsorption: 15m,
            fireAbsorption: 10m);
        var physical = new DamageTypeId("physical");
        var fire = new DamageTypeId("fire");
        var request = new CombatImpactResolutionRequest(
            attacker,
            defender,
            CombatActionCategory.PlayerNormalAttack,
            [
                new CombatAttackDamageComponent(physical, Component("blade", 100m), isPhysical: true),
                new CombatAttackDamageComponent(fire, Component("flame", 100m))
            ],
            new Dictionary<DamageTypeId, DamageResistanceProfile>
            {
                [physical] = Profile(physical),
                [fire] = Profile(fire)
            },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.None,
            wasWithinPerfectWindow: false,
            attackSignatureLog: 0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(162m, result.Value.DamageAfterActionCap);
        Assert.Equal(10m, result.Value.Defense!.Components[0].DerivedFlatDefense);
        Assert.Equal(0.15m, result.Value.Defense.Components[0].DerivedAbsorption);
        Assert.Equal(5m, result.Value.Defense.Components[1].DerivedFlatDefense);
        Assert.Equal(0.10m, result.Value.Defense.Components[1].DerivedAbsorption);
        Assert.Equal(838m, result.Value.DefenderImpact.State.Vitality.CurrentBar!.Current);
        Assert.Equal(16.2m, result.Value.DefenderDirectPosturePressure);
        Assert.Equal(16.2m, result.Value.DefenderImpact.PosturePressureApplied);
        Assert.Null(result.Value.Resonance);
    }



    [Fact]
    public void Execution_quality_multiplier_is_applied_before_defensive_calculation()
    {
        var attacker = CreateCombatant("player", CombatantRole.Player);
        var defender = CreateCombatant("enemy", CombatantRole.Enemy);
        var physical = new DamageTypeId("physical");
        var request = new CombatImpactResolutionRequest(
            attacker,
            defender,
            CombatActionCategory.PlayerNormalAttack,
            [new CombatAttackDamageComponent(physical, Component("blade", 100m), isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile> { [physical] = Profile(physical) },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.None,
            false,
            0m,
            ResonanceParameters).WithExecutionQualityMultiplier(0.65m);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(65m, result.Value.DamageBeforeActionCap);
        Assert.Equal(65m, result.Value.DamageAfterActionCap);
    }

    [Fact]
    public void Execution_quality_multiplier_rejects_values_outside_zero_to_one()
    {
        var attacker = CreateCombatant("player", CombatantRole.Player);
        var defender = CreateCombatant("enemy", CombatantRole.Enemy);
        var physical = new DamageTypeId("physical");
        var request = new CombatImpactResolutionRequest(
            attacker,
            defender,
            CombatActionCategory.PlayerNormalAttack,
            [new CombatAttackDamageComponent(physical, Component("blade", 100m), isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile> { [physical] = Profile(physical) },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.None,
            false,
            0m,
            ResonanceParameters);

        Assert.Throws<ArgumentOutOfRangeException>(() => request.WithExecutionQualityMultiplier(1.01m));
        Assert.Throws<ArgumentOutOfRangeException>(() => request.WithExecutionQualityMultiplier(-0.01m));
    }

    [Fact]
    public void Vitality_to_posture_conversion_uses_only_damage_actually_applied_when_remaining_vitality_is_lower()
    {
        var player = CreateCombatant("player", CombatantRole.Player);
        var enemy = CreateCombatant(
            "enemy", CombatantRole.Enemy,
            vitalityMaximum: 1_000m,
            vitalityCurrent: 50m);
        var physical = new DamageTypeId("physical");
        var request = new CombatImpactResolutionRequest(
            player,
            enemy,
            CombatActionCategory.PlayerNormalAttack,
            [new CombatAttackDamageComponent(physical, Component("strike", 100m), isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile> { [physical] = Profile(physical) },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.None,
            false,
            0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(50m, result.Value.DefenderImpact.VitalityDamageApplied);
        Assert.Equal(50m, result.Value.DefenderImpact.VitalityDamageOverflow);
        Assert.Equal(5m, result.Value.DefenderDirectPosturePressure);
        Assert.Equal(5m, result.Value.DefenderImpact.PosturePressureApplied);
    }

    [Fact]
    public void Derived_absorption_and_profile_resistance_share_the_sixty_percent_ordinary_mitigation_ceiling()
    {
        var player = CreateCombatant("player", CombatantRole.Player);
        var enemy = CreateCombatant(
            "enemy", CombatantRole.Enemy,
            physicalAbsorption: 30m);
        var physical = new DamageTypeId("physical");
        var profile = new DamageResistanceProfile(
            physical,
            flatDefense: 0m,
            statResistanceCap: 0m,
            equipmentResistance: 0.20m,
            stateResistance: 0.20m,
            minimumTotalResistance: 0m,
            maximumTotalResistance: 1m,
            vulnerabilityMultiplier: 1m);
        var request = new CombatImpactResolutionRequest(
            player,
            enemy,
            CombatActionCategory.PlayerNormalAttack,
            [new CombatAttackDamageComponent(physical, Component("strike", 100m), isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile> { [physical] = profile },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.None,
            false,
            0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(40m, result.Value.DamageAfterActionCap);
        Assert.Equal(0.60m, result.Value.Defense!.Components[0].TotalResistance);
    }

    [Fact]
    public void Normal_block_stops_only_physical_component_while_elemental_damage_passes_through()
    {
        var attacker = CreateCombatant("enemy", CombatantRole.Enemy);
        var defender = CreateCombatant(
            "player", CombatantRole.Player,
            postureBreakResistance: 0.10m);
        var physical = new DamageTypeId("physical");
        var fire = new DamageTypeId("fire");
        var request = new CombatImpactResolutionRequest(
            attacker,
            defender,
            CombatActionCategory.EnemyAttack,
            [
                new CombatAttackDamageComponent(physical, Component("weapon", 100m), isPhysical: true),
                new CombatAttackDamageComponent(fire, Component("fire", 100m))
            ],
            new Dictionary<DamageTypeId, DamageResistanceProfile> { [fire] = Profile(fire) },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.NormalBlock,
            false,
            0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(100m, result.Value.DamageAfterActionCap);
        Assert.Equal(900m, result.Value.DefenderImpact.State.Vitality.CurrentBar!.Current);
        Assert.Equal(10m, result.Value.DefenderDirectPosturePressure);
        Assert.Equal(90m, result.Value.DefenderBlockedPosturePressure);
        Assert.Equal(100m, result.Value.DefenderImpact.PosturePressureApplied);
        Assert.Null(result.Value.AttackerImpact);
    }

    [Fact]
    public void Player_perfect_block_distributes_resonance_ten_ninety_and_applies_each_recipients_own_resistance()
    {
        var enemy = CreateCombatant("enemy", CombatantRole.Enemy, postureBreakResistance: 0.10m);
        var player = CreateCombatant("player", CombatantRole.Player, postureBreakResistance: 0.10m);
        var physical = new DamageTypeId("physical");
        var request = new CombatImpactResolutionRequest(
            enemy,
            player,
            CombatActionCategory.EnemyAttack,
            [new CombatAttackDamageComponent(physical, Component("slash", 100m), isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile>(),
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.PerfectBlock,
            true,
            0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, result.Value.Resonance!.DefenderAssignedPressure);
        Assert.Equal(90m, result.Value.Resonance.AttackerAssignedPressure);
        Assert.Equal(9m, result.Value.DefenderBlockedPosturePressure);
        Assert.Equal(81m, result.Value.AttackerBlockedPosturePressure);
        Assert.Equal(9m, result.Value.DefenderImpact.State.Posture.Current);
        Assert.Equal(81m, result.Value.AttackerImpact!.State.Posture.Current);
        Assert.True(result.Value.DefenderImpactDebt > 0m);
        Assert.True(result.Value.AttackerImpactDebt > 0m);
    }

    [Fact]
    public void Enemy_perfect_block_discards_ninety_percent_without_affecting_player_attacker()
    {
        var player = CreateCombatant("player", CombatantRole.Player);
        var enemy = CreateCombatant("enemy", CombatantRole.Enemy);
        var physical = new DamageTypeId("physical");
        var request = new CombatImpactResolutionRequest(
            player,
            enemy,
            CombatActionCategory.PlayerNormalAttack,
            [new CombatAttackDamageComponent(physical, Component("thrust", 100m), isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile>(),
            new CombatAttackResponseDefinition(CombatAttackClass.Thrust, true, true),
            CombatDefenseResponse.PerfectBlock,
            true,
            0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, result.Value.Resonance!.DefenderAssignedPressure);
        Assert.Equal(90m, result.Value.Resonance.DiscardedPressure);
        Assert.Equal(10m, result.Value.DefenderImpact.PosturePressureApplied);
        Assert.Null(result.Value.AttackerImpact);
        Assert.Equal(0m, player.Resources.Posture.Current);
    }

    [Fact]
    public void Perfect_block_rejects_sweeps_and_responses_outside_the_perfect_window()
    {
        Assert.Throws<ArgumentException>(() =>
            new CombatAttackResponseDefinition(CombatAttackClass.Sweep, false, true));

        var enemy = CreateCombatant("enemy", CombatantRole.Enemy);
        var player = CreateCombatant("player", CombatantRole.Player);
        var physical = new DamageTypeId("physical");
        var request = new CombatImpactResolutionRequest(
            enemy,
            player,
            CombatActionCategory.EnemyAttack,
            [new CombatAttackDamageComponent(physical, Component("slash", 100m), isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile>(),
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.PerfectBlock,
            false,
            0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsFailure);
        Assert.Equal("combat.impact.perfect_block_outside_window", result.Error!.Code);
    }

    [Fact]
    public void Normal_block_against_thrust_requires_a_shield()
    {
        var enemy = CreateCombatant("enemy", CombatantRole.Enemy);
        var player = CreateCombatant("player", CombatantRole.Player, hasShield: false);
        var physical = new DamageTypeId("physical");
        var request = new CombatImpactResolutionRequest(
            enemy,
            player,
            CombatActionCategory.EnemyAttack,
            [new CombatAttackDamageComponent(physical, Component("thrust", 100m), isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile>(),
            new CombatAttackResponseDefinition(CombatAttackClass.Thrust, true, true),
            CombatDefenseResponse.NormalBlock,
            false,
            0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsFailure);
        Assert.Equal("combat.impact.thrust_requires_shield", result.Error!.Code);
    }

    [Fact]
    public void Player_normal_attack_cap_is_applied_after_defense_but_not_to_combat_arts_or_enemy_attacks()
    {
        var player = CreateCombatant("player", CombatantRole.Player, vitalityMaximum: 5_000m, vitalityCurrent: 5_000m);
        var enemy = CreateCombatant("enemy", CombatantRole.Enemy, vitalityMaximum: 5_000m, vitalityCurrent: 5_000m);
        var physical = new DamageTypeId("physical");
        var component = new CombatAttackDamageComponent(physical, Component("heavy", 3_000m), isPhysical: true);

        var normalRequest = new CombatImpactResolutionRequest(
            player, enemy, CombatActionCategory.PlayerNormalAttack,
            [component], new Dictionary<DamageTypeId, DamageResistanceProfile> { [physical] = Profile(physical) },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.None, false, 0m, ResonanceParameters);

        var artRequest = new CombatImpactResolutionRequest(
            player, enemy, CombatActionCategory.PlayerCombatArt,
            [component], new Dictionary<DamageTypeId, DamageResistanceProfile> { [physical] = Profile(physical) },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.None, false, 0m, ResonanceParameters);

        var coordinator = CreateCoordinator();
        var normal = coordinator.Resolve(normalRequest);
        var art = coordinator.Resolve(artRequest);

        Assert.True(normal.IsSuccess);
        Assert.True(art.IsSuccess);
        Assert.True(normal.Value.ActionDamageCapApplied);
        Assert.Equal(2_500m, normal.Value.DamageAfterActionCap);
        Assert.False(art.Value.ActionDamageCapApplied);
        Assert.Equal(3_000m, art.Value.DamageAfterActionCap);
    }

    [Fact]
    public void Energy_affinity_and_explicitly_confirmed_critical_are_applied_before_defense()
    {
        var player = CreateCombatant("player", CombatantRole.Player);
        var enemy = CreateCombatant("enemy", CombatantRole.Enemy);
        var arcane = new DamageTypeId("arcane");
        var request = new CombatImpactResolutionRequest(
            player,
            enemy,
            CombatActionCategory.PlayerNormalAttack,
            [
                new CombatAttackDamageComponent(
                    arcane,
                    Component("natural-energy", 100m),
                    attackerEnergy: EnergyType.NaturalEnergy,
                    defenderEnergy: EnergyType.Aura,
                    criticalHitConfirmed: true)
            ],
            new Dictionary<DamageTypeId, DamageResistanceProfile> { [arcane] = Profile(arcane) },
            new CombatAttackResponseDefinition(CombatAttackClass.Other, false, false),
            CombatDefenseResponse.None,
            false,
            0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Affinities);
        Assert.Equal(1.50m, result.Value.Affinities[0].Multiplier);
        Assert.Equal(300m, result.Value.DamageAfterActionCap);
    }


    [Fact]
    public void Contextual_counterattack_multiplier_is_applied_only_when_the_action_system_confirms_the_counter()
    {
        var player = CreateCombatant("player", CombatantRole.Player, counterMultiplier: 1.75m);
        var enemy = CreateCombatant("enemy", CombatantRole.Enemy);
        var physical = new DamageTypeId("physical");
        var request = new CombatImpactResolutionRequest(
            player,
            enemy,
            CombatActionCategory.PlayerNormalAttack,
            [
                new CombatAttackDamageComponent(
                    physical,
                    Component("counter", 100m),
                    isPhysical: true,
                    isContextualCounterattack: true)
            ],
            new Dictionary<DamageTypeId, DamageResistanceProfile> { [physical] = Profile(physical) },
            new CombatAttackResponseDefinition(CombatAttackClass.Other, false, false),
            CombatDefenseResponse.None,
            false,
            0m,
            ResonanceParameters);

        var result = CreateCoordinator().Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(175m, result.Value.DamageAfterActionCap);
    }

    [Fact]
    public void Registered_consumers_receive_state_eligibility_and_resolved_impact()
    {
        var coordinator = new CalculationCoordinator();
        var stateSink = new TestStateSink();
        var eligibilitySink = new TestEligibilitySink();
        var eventSink = new TestImpactEventSink();

        CombatImpactConsumerRegistration.Register(
            coordinator,
            stateSink,
            eligibilitySink,
            eventSink);

        var enemy = CreateCombatant("enemy", CombatantRole.Enemy);
        var player = CreateCombatant("player", CombatantRole.Player, postureCurrent: 99m);
        var physical = new DamageTypeId("physical");
        var request = new CombatImpactResolutionRequest(
            enemy,
            player,
            CombatActionCategory.EnemyAttack,
            [new CombatAttackDamageComponent(physical, Component("slash", 100m), isPhysical: true)],
            new Dictionary<DamageTypeId, DamageResistanceProfile>(),
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.NormalBlock,
            false,
            0m,
            ResonanceParameters);

        var result = new CombatImpactResolutionCoordinator(coordinator).Resolve(request);

        Assert.True(result.IsSuccess);
        Assert.True(stateSink.States.ContainsKey(player.EntityId));
        Assert.True(eligibilitySink.Eligibility[player.EntityId]);
        Assert.NotNull(eventSink.LastImpact);
        Assert.Equal(3, coordinator.GetRelationships().Count);
        Assert.Equal(2, coordinator.GetRelationships().Count(relationship =>
            relationship.ProducerId == CombatImpactResolutionCoordinator.CombatantStateProducerId));
    }

    private sealed class TestStateSink : ICombatantCombatStateSink
    {
        public Dictionary<EntityId, (CombatantResourceState State, decimal Debt)> States { get; } = [];
        public void Update(EntityId entityId, CombatantResourceState resources, decimal impactDebt) =>
            States[entityId] = (resources, impactDebt);
    }

    private sealed class TestEligibilitySink : IMuertebenditaEligibilitySink
    {
        public Dictionary<EntityId, bool> Eligibility { get; } = [];
        public void SetEligible(EntityId entityId, bool isEligible) => Eligibility[entityId] = isEligible;
    }

    private sealed class TestImpactEventSink : ICombatImpactEventSink
    {
        public CombatImpactResolutionResult? LastImpact { get; private set; }
        public Guid? LastImpactId { get; private set; }
        public void Publish(Guid impactId, CombatImpactResolutionResult impact)
        {
            LastImpactId = impactId;
            LastImpact = impact;
        }
    }
}
