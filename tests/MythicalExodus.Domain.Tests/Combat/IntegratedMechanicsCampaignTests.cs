using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;
using MythicalExodus.Domain.Statistics;
using MythicalExodus.Headless.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

/// <summary>
/// Cross-system scenarios that validate the composition of mechanics already
/// implemented by the domain and headless runtime. These tests deliberately
/// avoid introducing gameplay rules that are not part of the current contracts.
/// </summary>
public sealed class IntegratedMechanicsCampaignTests
{
    [Fact]
    public void Boss_vitality_depletion_drives_all_authored_phase_transitions_to_defeat()
    {
        var boss = new BossPhaseState(
            new BossPhaseProfile(3, new[] { 2, 3 }),
            CreateResources([100m, 100m, 100m], posture: 50m));
        var applier = new CombatResourceImpactApplier();

        var firstImpact = applier.Apply(boss.Resources, new CombatResourceImpact(100m, 0m));
        Assert.True(firstImpact.IsSuccess);
        Assert.Equal(1, firstImpact.Value.VitalityBarsDepleted);

        var phaseTwo = boss.TryAdvanceAfterBarDepletion(
            firstImpact.Value.State,
            SimulationInstant.Zero,
            SimulationDuration.FromTicks(5),
            SimulationDuration.FromTicks(10));
        Assert.True(phaseTwo.IsSuccess);
        Assert.Equal(2, phaseTwo.Value.CurrentPhase);
        Assert.Equal(BossPhaseTransitionStatus.VulnerabilityWindow, phaseTwo.Value.Status);
        Assert.Equal(20m, phaseTwo.Value.Resources.Posture.Current);

        var invulnerable = phaseTwo.Value.AdvanceTo(new SimulationInstant(5));
        Assert.Equal(BossPhaseTransitionStatus.InvulnerableTransition, invulnerable.Status);
        Assert.True(invulnerable.IsInvulnerable);

        var activePhaseTwo = invulnerable.AdvanceTo(new SimulationInstant(15));
        Assert.Equal(BossPhaseTransitionStatus.Active, activePhaseTwo.Status);

        var secondImpact = applier.Apply(activePhaseTwo.Resources, new CombatResourceImpact(100m, 0m));
        Assert.True(secondImpact.IsSuccess);
        var phaseThree = activePhaseTwo.TryAdvanceAfterBarDepletion(
            secondImpact.Value.State,
            new SimulationInstant(15),
            SimulationDuration.FromTicks(5),
            SimulationDuration.FromTicks(10));
        Assert.True(phaseThree.IsSuccess);
        Assert.Equal(3, phaseThree.Value.CurrentPhase);

        var phaseThreeActive = phaseThree.Value.AdvanceTo(new SimulationInstant(30));
        var finalImpact = applier.Apply(phaseThreeActive.Resources, new CombatResourceImpact(100m, 0m));
        Assert.True(finalImpact.IsSuccess);

        var defeated = phaseThreeActive.TryAdvanceAfterBarDepletion(
            finalImpact.Value.State,
            new SimulationInstant(30),
            SimulationDuration.FromTicks(5),
            SimulationDuration.FromTicks(10));
        Assert.True(defeated.IsSuccess);
        Assert.Equal(BossPhaseTransitionStatus.Defeated, defeated.Value.Status);
        Assert.Empty(defeated.Value.Resources.Vitality.Bars);
    }

    [Fact]
    public void Resistant_enemy_execution_chain_can_complete_and_retire_its_nemesis_record()
    {
        var resolver = new MuertebenditaExecutionResolver();
        var resources = CreateResources([100m, 80m, 60m], posture: 50m);

        var first = resolver.Execute(resources, MuertebenditaResistance.Resistant);
        Assert.True(first.IsSuccess);
        Assert.False(first.Value.EnemyDefeated);
        Assert.Equal(1, first.Value.VitalityBarsConsumed);

        var secondReady = first.Value.State.TrySetPostureValue(50m);
        Assert.True(secondReady.IsSuccess);
        var second = resolver.Execute(secondReady.Value, MuertebenditaResistance.Resistant);
        Assert.True(second.IsSuccess);
        Assert.False(second.Value.EnemyDefeated);
        Assert.Equal(1, second.Value.VitalityBarsConsumed);

        var finalReady = second.Value.State.TrySetPostureValue(50m);
        Assert.True(finalReady.IsSuccess);
        var finalExecution = resolver.Execute(finalReady.Value, MuertebenditaResistance.Resistant);
        Assert.True(finalExecution.IsSuccess);
        Assert.True(finalExecution.Value.EnemyDefeated);
        Assert.Empty(finalExecution.Value.State.Vitality.Bars);

        var nemesisId = EntityId.New();
        var repository = new InMemoryNemesisRepository();
        Assert.True(repository.TryAdd(
            NemesisProgressionState.Create(nemesisId, NemesisEnemyCategory.Special, EntityId.New())));
        var coordinator = new NemesisFinalExecutionCoordinator(repository);
        var executionId = EntityId.New();

        var opportunity = coordinator.OpenOpportunity(
            nemesisId,
            EntityId.New(),
            executionId,
            finalExecution.Value,
            supportsFinalExecution: true);

        Assert.True(opportunity.IsSuccess);
        Assert.Equal(NemesisLifecycleStatus.KneelingForFinalExecution,
            repository.Find(nemesisId)!.LifecycleStatus);

        var retired = coordinator.Complete(nemesisId, executionId);
        Assert.True(retired.IsSuccess);
        Assert.Equal(NemesisFinalExecutionUpdateStatus.PermanentlyRetired, retired.Value.Status);
        Assert.True(repository.Find(nemesisId)!.IsPermanentlyRetired);
    }

    [Fact]
    public void Player_defeat_records_nemesis_then_resurrection_and_later_defeat_promote_same_record()
    {
        var enemyId = EntityId.New();
        var checkpoint = EntityId.New();
        var repository = new InMemoryNemesisRepository();
        var coordinator = new PlayerDefeatCoordinator(repository);

        var firstDefeat = coordinator.Process(
            new PlayerDefeatOutcome(
                EntityId.New(),
                EntityId.New(),
                new NemesisDefeatCredit(enemyId, NemesisEnemyCategory.Normal)),
            new PlayerResurrectionState(new ResurrectionState(1, 100m), checkpoint));

        Assert.True(firstDefeat.IsSuccess);
        Assert.Equal(PlayerResurrectionPhase.AwaitingDecision, firstDefeat.Value.ResurrectionState.Phase);
        Assert.Equal(1, repository.Find(enemyId)!.Rank);

        var modifier = new StatModifier(
            EntityId.New(),
            EntityId.New(),
            new StatId("strength"),
            StatModifierOperation.Multiplier,
            0.9m);
        var debuff = new ResurrectionDebuffDefinition(
            SimulationDuration.FromTicks(30),
            [modifier]);
        var resurrected = firstDefeat.Value.ResurrectionState.TryResurrect(
            ResurrectionChargeKind.Initial,
            debuff,
            new SimulationInstant(10));

        Assert.True(resurrected.IsSuccess);
        Assert.Equal(PlayerResurrectionPhase.Alive, resurrected.Value.Phase);
        Assert.NotNull(resurrected.Value.ActiveDebuff);
        Assert.Equal(checkpoint, resurrected.Value.LastRestPointId);

        var laterDefeat = coordinator.Process(
            new PlayerDefeatOutcome(
                EntityId.New(),
                EntityId.New(),
                new NemesisDefeatCredit(enemyId, NemesisEnemyCategory.Normal)),
            new PlayerResurrectionState(new ResurrectionState(1, 100m), checkpoint));

        Assert.True(laterDefeat.IsSuccess);
        Assert.Equal(NemesisProgressionUpdateStatus.RankPromoted, laterDefeat.Value.NemesisUpdate!.Status);
        Assert.Equal(2, repository.Find(enemyId)!.Rank);
    }

    [Fact]
    public void Runtime_processes_a_multi_impact_exchange_as_one_ordered_batch_and_acknowledges_outbox()
    {
        var savePath = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString("N"),
            "integrated-mechanics.json");

        try
        {
            var runtime = new HeadlessCombatRuntime(savePath, ticksPerSecond: 60m);
            var attacker = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));
            var defender = new PlayerCharacter(
                EntityId.New(),
                PlayerClass.Warrior,
                PlayerClassDefaults.GetInitialAttributes(PlayerClass.Warrior));

            runtime.PlayerCharacters.Save(attacker);
            runtime.PlayerCharacters.Save(defender);
            runtime.RegisterCombatant(CombatantDefinition.ForPlayer(attacker, 100m, 2m));
            runtime.RegisterCombatant(new CombatantDefinition(
                defender.Id,
                CombatantRole.Player,
                defender.Attributes,
                impactDebtCapacity: 100m,
                impactDebtDecayTimeSeconds: 2m,
                vitalityBarMaximums: [1_000_000m],
                maximumPosture: 1_000m));

            var initialDefender = runtime.CreateImpactContext(defender.Id).Value;
            const int impactCount = 32;
            var requests = Enumerable.Range(0, impactCount)
                .Select(_ => CreateImpactRequest(runtime, attacker.Id, defender.Id))
                .ToArray();

            var result = runtime.AdvanceAndProcess(
                SimulationDuration.FromTicks(1),
                requests);

            Assert.True(result.IsSuccess);
            Assert.Equal(impactCount, result.Value.ImpactBatch.Count);
            Assert.Equal(impactCount, runtime.PublishedImpacts.Count);
            Assert.Equal(1L, runtime.Now.Tick);

            var finalDefender = runtime.CreateImpactContext(defender.Id).Value;
            Assert.All(result.Value.ImpactBatch, impact =>
                Assert.True(impact.DefenderImpact.VitalityDamageApplied > 0m));

            var totalAppliedVitalityDamage = result.Value.ImpactBatch.Sum(
                impact => impact.DefenderImpact.VitalityDamageApplied);
            var actualVitalityDamage =
                initialDefender.Resources.Vitality.CurrentBar!.Current -
                finalDefender.Resources.Vitality.CurrentBar!.Current;
            Assert.Equal(totalAppliedVitalityDamage, actualVitalityDamage);

            // Each impact commits one revision; the subsequent temporal pass commits one more.
            Assert.Equal(initialDefender.StateRevision + impactCount + 1, finalDefender.StateRevision);

            // All notifications were accepted and acknowledged during the runtime step.
            // A retry must not replay already delivered impacts.
            Assert.Equal(0, runtime.RetryImpactOutbox());
            Assert.Equal(impactCount, runtime.PublishedImpacts.Count);
        }
        finally
        {
            var directory = Path.GetDirectoryName(savePath)!;
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private static CombatantResourceState CreateResources(
        IReadOnlyList<decimal> vitalityBars,
        decimal posture)
    {
        var bars = vitalityBars.Select((maximum, index) =>
            new ResourcePool(
                new ResourceId($"vitality-{index + 1}"),
                maximum,
                maximum));
        return new CombatantResourceState(
            new VitalityTrack(bars),
            new ResourcePool(new ResourceId("posture"), posture, 50m));
    }

    private static CombatImpactResolutionRequest CreateImpactRequest(
        HeadlessCombatRuntime runtime,
        EntityId attackerId,
        EntityId defenderId)
    {
        var physical = new DamageTypeId("physical");
        return new CombatImpactResolutionRequest(
            runtime.CreateImpactContext(attackerId).Value,
            runtime.CreateImpactContext(defenderId).Value,
            CombatActionCategory.PlayerNormalAttack,
            [
                new CombatAttackDamageComponent(
                    physical,
                    new OffensiveDamageComponentDefinition("stress-strike", 10_000m, []),
                    isPhysical: true)
            ],
            new Dictionary<DamageTypeId, DamageResistanceProfile>
            {
                [physical] = new DamageResistanceProfile(physical, 0m, 0m, 0m, 0m, 0m, 0.60m, 1m)
            },
            new CombatAttackResponseDefinition(CombatAttackClass.Slash, true, true),
            CombatDefenseResponse.None,
            wasWithinPerfectWindow: false,
            attackSignatureLog: 0m,
            new ImpactResonanceParameters(100m, 100m, 100m, 100m));
    }

    private sealed class InMemoryNemesisRepository : INemesisProgressionRepository
    {
        private readonly Dictionary<EntityId, NemesisProgressionState> _states = [];

        public NemesisProgressionState? Find(EntityId nemesisId) =>
            _states.GetValueOrDefault(nemesisId);

        public IReadOnlyCollection<NemesisProgressionState> FindAll() =>
            _states.Values.ToArray();

        public bool TryAdd(NemesisProgressionState state) =>
            _states.TryAdd(state.NemesisId, state);

        public bool TryUpdate(
            NemesisProgressionState expectedState,
            NemesisProgressionState updatedState)
        {
            if (!_states.TryGetValue(expectedState.NemesisId, out var current) ||
                !ReferenceEquals(current, expectedState))
                return false;

            _states[updatedState.NemesisId] = updatedState;
            return true;
        }
    }
}
