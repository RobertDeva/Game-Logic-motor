using MythicalExodus.Domain.Calculations;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Calculations;

/// <summary>
/// Single application-level point of coordination for a combat impact. It orders
/// offense, energy affinity, defense, block resonance, Vitality-to-Posture
/// conversion and immutable resource application. It owns no damage formula.
/// </summary>
public sealed class CombatImpactResolutionCoordinator
{
    public const string OffensiveProducerId = "combat.impact.offensive";
    public const string AffinityProducerId = "combat.impact.energy-affinity";
    public const string DefensiveProducerId = "combat.impact.defensive";
    public const string ResonanceProducerId = "combat.impact.resonance";
    public const string DirectPostureProducerId = "combat.impact.direct-posture";
    public const string CombatantStateProducerId = "combat.impact.combatant-state";
    public const string CombatantStateBatchProducerId = "combat.impact.combatant-state-batch";
    public const string ResolvedImpactProducerId = "combat.impact.resolved";

    public const decimal PlayerNormalAttackDamageCap = 2_500m;

    private readonly CalculationCoordinator _coordinator;
    private readonly ICalculationModule<OffensiveDamageCalculationInput, Result<OffensiveDamageCalculationResult>> _offensiveCalculator;
    private readonly ICalculationModule<DefensiveDamageCalculationInput, Result<DefensiveDamageCalculationResult>> _defensiveCalculator;
    private readonly EnergyAffinityResolver _affinityResolver;
    private readonly CombatResourceImpactApplier _impactApplier;
    private readonly CombatPosturePressureComposer _posturePressureComposer;

    public CombatImpactResolutionCoordinator(
        CalculationCoordinator coordinator,
        ICalculationModule<OffensiveDamageCalculationInput, Result<OffensiveDamageCalculationResult>>? offensiveCalculator = null,
        ICalculationModule<DefensiveDamageCalculationInput, Result<DefensiveDamageCalculationResult>>? defensiveCalculator = null,
        EnergyAffinityResolver? affinityResolver = null,
        CombatResourceImpactApplier? impactApplier = null,
        VitalityPostureConversionCalculator? vitalityPostureCalculator = null)
    {
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _offensiveCalculator = offensiveCalculator ?? new OffensiveDamageCalculator();
        _defensiveCalculator = defensiveCalculator ?? new DefensiveDamageCalculator();
        _affinityResolver = affinityResolver ?? new EnergyAffinityResolver();
        _impactApplier = impactApplier ?? new CombatResourceImpactApplier();
        _posturePressureComposer = new CombatPosturePressureComposer(vitalityPostureCalculator);
    }

    public Result<CombatImpactResolutionResult> Resolve(CombatImpactResolutionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var responseValidation = ValidateDefenseResponse(request);
        if (responseValidation is not null)
            return Result<CombatImpactResolutionResult>.Failure(responseValidation);

        var offensiveResult = _offensiveCalculator.Calculate(new OffensiveDamageCalculationInput(
            request.Attacker.Attributes,
            request.Components.Select(component => component.Definition)));

        if (offensiveResult.IsFailure)
            return Result<CombatImpactResolutionResult>.Failure(offensiveResult.Error!);

        var offensiveByKey = offensiveResult.Value.Components.ToDictionary(
            component => component.ComponentKey,
            StringComparer.Ordinal);
        var affinityResults = new List<EnergyAffinityResult>();
        var incomingComponents = new List<IncomingDamageComponent>();
        var blockedPhysicalPower = 0m;

        foreach (var component in request.Components)
        {
            var offensiveComponent = offensiveByKey[component.Definition.ComponentKey];
            // Physical execution quality is applied before affinity, armor, resistance and absorption.
            var componentPower = offensiveComponent.FinalPower * request.ExecutionQualityMultiplier;

            if (component.IsContextualCounterattack)
            {
                var counterMultiplier = request.Attacker.OffensiveStatistics.CounterAttackMultiplier.Value;
                if (counterMultiplier < 0m)
                {
                    return Failure(
                        "combat.impact.invalid_counterattack_multiplier",
                        "The derived counterattack multiplier cannot be negative.");
                }

                componentPower *= counterMultiplier;
            }

            var isBlockedPhysical = component.IsPhysical &&
                                    request.DefenseResponse != CombatDefenseResponse.None;

            if (isBlockedPhysical)
            {
                // Critical damage modifies Vitality by default, not blocked Posture.
                blockedPhysicalPower += componentPower;
                continue;
            }

            if (component.AttackerEnergy.HasValue && component.DefenderEnergy.HasValue)
            {
                var affinity = _affinityResolver.Calculate(new EnergyAffinityInput(
                    component.AttackerEnergy.Value,
                    component.DefenderEnergy.Value,
                    componentPower));

                if (affinity.IsFailure)
                    return Result<CombatImpactResolutionResult>.Failure(affinity.Error!);

                affinityResults.Add(affinity.Value);
                componentPower = affinity.Value.DamageAfterAffinity;
            }

            if (component.CriticalHitConfirmed)
            {
                var criticalMultiplier = request.Attacker.OffensiveStatistics.CriticalDamageMultiplier.Value;
                if (criticalMultiplier < 0m)
                {
                    return Failure(
                        "combat.impact.invalid_critical_multiplier",
                        "The derived critical damage multiplier cannot be negative.");
                }

                // Critical outcome is supplied by the upstream action/critical resolver.
                // This coordinator applies the derived multiplier but does not invent a chance roll.
                componentPower *= criticalMultiplier;
            }

            incomingComponents.Add(new IncomingDamageComponent(
                component.Definition.ComponentKey,
                component.DamageType,
                componentPower));
        }

        DefensiveDamageCalculationResult? defensiveCalculation = null;
        if (incomingComponents.Count > 0)
        {
            var defensiveResult = _defensiveCalculator.Calculate(new DefensiveDamageCalculationInput(
                request.Defender.Attributes,
                incomingComponents,
                request.ResistanceProfiles,
                request.Defender.DefenseStatistics));

            if (defensiveResult.IsFailure)
                return Result<CombatImpactResolutionResult>.Failure(defensiveResult.Error!);

            defensiveCalculation = defensiveResult.Value;
        }

        var damageBeforeCap = defensiveCalculation?.TotalDamage ?? 0m;
        var capApplies = request.ActionCategory == CombatActionCategory.PlayerNormalAttack;
        var damageAfterCap = capApplies
            ? Math.Min(damageBeforeCap, PlayerNormalAttackDamageCap)
            : damageBeforeCap;
        var capWasApplied = capApplies && damageBeforeCap > PlayerNormalAttackDamageCap;

        var vitalityApplication = _impactApplier.Apply(
            request.Defender.Resources,
            new CombatResourceImpact(damageAfterCap, 0m, request.Attacker.EntityId));

        if (vitalityApplication.IsFailure)
            return Result<CombatImpactResolutionResult>.Failure(vitalityApplication.Error!);

        var actualVitalityDamage = vitalityApplication.Value.VitalityDamageApplied;
        var maximumTotalVitality = request.Defender.Resources.Vitality.Bars.Sum(bar => bar.Maximum);
        var maximumPosture = request.Defender.Resources.Posture.Maximum;
        var directPosturePressure = 0m;

        ImpactResonanceResult? resonanceResult = null;
        var defenderBlockedPosturePressure = 0m;
        var attackerBlockedPosturePressure = 0m;
        var defenderImpactDebt = request.Defender.ImpactDebt;
        var attackerImpactDebt = request.Attacker.ImpactDebt;

        if (blockedPhysicalPower > 0m)
        {
            var guardKind = ResolveGuardKind(request);
            var defenderProfile = request.Defender.CreateImpactRecipientProfile();
            var attackerProfile = guardKind == ImpactGuardKind.PlayerPerfectBlock
                ? request.Attacker.CreateImpactRecipientProfile()
                : null;

            var resonanceInput = new ImpactResonanceInput(
                blockedPhysicalPower,
                request.Attacker.PostureStatistics.PostureBreakPowerRating.Value,
                request.AttackSignatureLog,
                guardKind,
                defenderProfile,
                attackerProfile);

            resonanceResult = new ImpactResonanceCalculator(request.ResonanceParameters).Calculate(resonanceInput);

            var defenderBreakResistance = request.Defender.PostureStatistics.PostureBreakResistance.Value;
            if (defenderBreakResistance < 0m || defenderBreakResistance > 1m)
            {
                return Failure(
                    "combat.impact.invalid_defender_posture_resistance",
                    "Derived Posture-break resistance must be between zero and one.");
            }

            defenderBlockedPosturePressure =
                resonanceResult.DefenderReceivedPressure * (1m - defenderBreakResistance);
            defenderImpactDebt = resonanceResult.DefenderNewImpactDebt;

            if (resonanceResult.AttackerReceivedPressure > 0m)
            {
                var attackerBreakResistance = request.Attacker.PostureStatistics.PostureBreakResistance.Value;
                if (attackerBreakResistance < 0m || attackerBreakResistance > 1m)
                {
                    return Failure(
                        "combat.impact.invalid_attacker_posture_resistance",
                        "Derived Posture-break resistance must be between zero and one.");
                }

                attackerBlockedPosturePressure =
                    resonanceResult.AttackerReceivedPressure * (1m - attackerBreakResistance);
                attackerImpactDebt = resonanceResult.AttackerNewImpactDebt ?? request.Attacker.ImpactDebt;
            }
        }

        var postureBreakdown = _posturePressureComposer.Compose(
            actualVitalityDamage,
            maximumTotalVitality,
            maximumPosture,
            defenderBlockedPosturePressure);
        directPosturePressure = postureBreakdown.DirectVitalityPressure;
        var totalDefenderPosturePressure = postureBreakdown.TotalPressure;
        var postureApplication = _impactApplier.Apply(
            vitalityApplication.Value.State,
            new CombatResourceImpact(0m, totalDefenderPosturePressure, request.Attacker.EntityId));

        if (postureApplication.IsFailure)
            return Result<CombatImpactResolutionResult>.Failure(postureApplication.Error!);

        var defenderImpact = new CombatImpactResult(
            postureApplication.Value.State,
            vitalityApplication.Value.VitalityDamageApplied,
            vitalityApplication.Value.VitalityDamageOverflow,
            postureApplication.Value.PosturePressureApplied,
            vitalityApplication.Value.VitalityBarsDepleted,
            request.Attacker.EntityId);

        CombatImpactResult? attackerImpact = null;
        if (attackerBlockedPosturePressure > 0m ||
            attackerImpactDebt != request.Attacker.ImpactDebt)
        {
            var attackerPostureApplication = _impactApplier.Apply(
                request.Attacker.Resources,
                new CombatResourceImpact(0m, attackerBlockedPosturePressure, request.Defender.EntityId));

            if (attackerPostureApplication.IsFailure)
                return Result<CombatImpactResolutionResult>.Failure(attackerPostureApplication.Error!);

            attackerImpact = new CombatImpactResult(
                attackerPostureApplication.Value.State,
                0m,
                0m,
                attackerPostureApplication.Value.PosturePressureApplied,
                0,
                request.Defender.EntityId);
        }

        var resolved = new CombatImpactResolutionResult(
            offensiveResult.Value,
            affinityResults,
            defensiveCalculation,
            resonanceResult,
            defenderImpact,
            attackerImpact,
            damageBeforeCap,
            damageAfterCap,
            capWasApplied,
            directPosturePressure,
            defenderBlockedPosturePressure,
            attackerBlockedPosturePressure,
            defenderImpactDebt,
            attackerImpactDebt,
            request.Contacts);

        try
        {
            PublishResolvedContracts(request, resolved);
        }
        catch (CombatImpactCommitConflictException exception)
        {
            return Failure(
                "combat.impact.state_revision_conflict",
                exception.Message);
        }
        catch (Exception exception)
        {
            return Failure(
                "combat.impact.outbox_delivery_pending",
                $"The impact state was committed, but outbox delivery remains pending: {exception.Message}");
        }

        return Result<CombatImpactResolutionResult>.Success(resolved);
    }

    private void PublishResolvedContracts(
        CombatImpactResolutionRequest request,
        CombatImpactResolutionResult result)
    {
        var stateMutations = new List<CombatantImpactStateMutation>();
        if (HasAppliedImpact(result.DefenderImpact) ||
            result.DefenderImpactDebt != request.Defender.ImpactDebt)
        {
            stateMutations.Add(new CombatantImpactStateMutation(
                request.Defender.EntityId,
                request.Defender.Role,
                request.Defender.StateRevision,
                result.DefenderImpact.State,
                result.DefenderImpactDebt,
                result.DefenderImpact.PosturePressureApplied,
                result.DefenderImpact.PostureBroken || result.DefenderImpact.VitalityDepleted));
        }

        if (result.AttackerImpact is not null)
        {
            stateMutations.Add(new CombatantImpactStateMutation(
                request.Attacker.EntityId,
                request.Attacker.Role,
                request.Attacker.StateRevision,
                result.AttackerImpact.State,
                result.AttackerImpactDebt,
                result.AttackerImpact.PosturePressureApplied,
                result.AttackerImpact.PostureBroken || result.AttackerImpact.VitalityDepleted));
        }

        _coordinator.Publish(
            CombatantStateBatchProducerId,
            new CombatantImpactStateBatchConsumerContract(
                request.ImpactId, stateMutations.AsReadOnly(), result, request.ContentFingerprint));

        _coordinator.Publish(
            OffensiveProducerId,
            new OffensiveDamageConsumerContract(result.Offense));

        foreach (var affinity in result.Affinities)
        {
            _coordinator.Publish(
                AffinityProducerId,
                new EnergyAffinityConsumerContract(affinity));
        }

        if (result.Defense is not null)
        {
            _coordinator.Publish(
                DefensiveProducerId,
                new DefensiveDamageConsumerContract(result.Defense));
        }

        if (result.Resonance is not null)
        {
            _coordinator.Publish(
                ResonanceProducerId,
                new ImpactResonanceConsumerContract(result.Resonance));
        }

        if (result.DefenderDirectPosturePressure > 0m)
        {
            _coordinator.Publish(
                DirectPostureProducerId,
                new VitalityPostureConversionConsumerContract(result.DefenderDirectPosturePressure));
        }

        if (HasAppliedImpact(result.DefenderImpact) || result.DefenderImpactDebt != request.Defender.ImpactDebt)
        {
            _coordinator.Publish(
                CombatantStateProducerId,
                CreateStateContract(
                    request.Defender,
                    result.DefenderImpact,
                    result.DefenderImpactDebt));
        }

        if (result.AttackerImpact is not null)
        {
            _coordinator.Publish(
                CombatantStateProducerId,
                CreateStateContract(
                    request.Attacker,
                    result.AttackerImpact,
                    result.AttackerImpactDebt));
        }

        _coordinator.Publish(
            ResolvedImpactProducerId,
            new CombatImpactResolvedConsumerContract(request.ImpactId, result));
    }

    private static CombatantStateUpdatedConsumerContract CreateStateContract(
        CombatantImpactContext combatant,
        CombatImpactResult impact,
        decimal impactDebt) =>
        new(
            combatant.EntityId,
            combatant.Role,
            impact.State,
            impactDebt,
            impact.PostureBroken || impact.VitalityDepleted,
            impact);

    private static bool HasAppliedImpact(CombatImpactResult impact) =>
        impact.VitalityDamageApplied > 0m ||
        impact.VitalityBarsDepleted > 0 ||
        impact.PosturePressureApplied > 0m;

    private static ImpactGuardKind ResolveGuardKind(CombatImpactResolutionRequest request)
    {
        if (request.DefenseResponse == CombatDefenseResponse.NormalBlock)
            return ImpactGuardKind.NormalBlock;

        return request.Defender.Role == CombatantRole.Player
            ? ImpactGuardKind.PlayerPerfectBlock
            : ImpactGuardKind.EnemyPerfectBlock;
    }

    private static GameError? ValidateDefenseResponse(CombatImpactResolutionRequest request)
    {
        if (request.DefenseResponse == CombatDefenseResponse.None)
            return null;

        if (!request.Components.Any(component => component.IsPhysical))
        {
            return new GameError(
                "combat.impact.block_without_physical_component",
                "A block response requires at least one physical damage component.");
        }

        if (request.DefenseResponse == CombatDefenseResponse.NormalBlock)
        {
            if (!request.AttackResponseDefinition.AllowsNormalBlock)
            {
                return new GameError(
                    "combat.impact.normal_block_not_allowed",
                    "This attack definition does not permit a normal block.");
            }

            if (request.AttackResponseDefinition.AttackClass == CombatAttackClass.Thrust &&
                !request.Defender.HasShield)
            {
                return new GameError(
                    "combat.impact.thrust_requires_shield",
                    "A normal block against a thrust requires a shield.");
            }

            return null;
        }

        if (!request.AttackResponseDefinition.AllowsPerfectBlock)
        {
            return new GameError(
                "combat.impact.perfect_block_not_allowed",
                "This attack definition does not permit a perfect block.");
        }

        if (!request.WasWithinPerfectWindow)
        {
            return new GameError(
                "combat.impact.perfect_block_outside_window",
                "The perfect-block response was outside its valid timing window.");
        }

        if (request.Defender.Role == request.Attacker.Role)
        {
            return new GameError(
                "combat.impact.invalid_perfect_block_roles",
                "Perfect block requires a player and an enemy on opposing sides.");
        }

        return null;
    }

    private static Result<CombatImpactResolutionResult> Failure(string code, string message) =>
        Result<CombatImpactResolutionResult>.Failure(new GameError(code, message));
}
