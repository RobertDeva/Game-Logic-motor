using MythicalExodus.Domain.Calculations;
using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Calculations;

/// <summary>
/// Coordinates the ordered attack-damage workflow. Specialized calculators retain
/// their own formulas; this class only transforms the offensive output into the
/// defensive input and publishes each typed result to its registered consumers.
/// </summary>
public sealed class CombatDamageCalculationCoordinator
{
    public const string OffensiveProducerId = "combat.damage.offensive";
    public const string DefensiveProducerId = "combat.damage.defensive";

    private readonly CalculationCoordinator _coordinator;
    private readonly ICalculationModule<OffensiveDamageCalculationInput, Result<OffensiveDamageCalculationResult>> _offensiveCalculator;
    private readonly ICalculationModule<DefensiveDamageCalculationInput, Result<DefensiveDamageCalculationResult>> _defensiveCalculator;
    private readonly OffensiveDamageConsumerContractFactory _offensiveContractFactory;
    private readonly DefensiveDamageConsumerContractFactory _defensiveContractFactory;

    public CombatDamageCalculationCoordinator(
        CalculationCoordinator coordinator,
        ICalculationModule<OffensiveDamageCalculationInput, Result<OffensiveDamageCalculationResult>>? offensiveCalculator = null,
        ICalculationModule<DefensiveDamageCalculationInput, Result<DefensiveDamageCalculationResult>>? defensiveCalculator = null,
        OffensiveDamageConsumerContractFactory? offensiveContractFactory = null,
        DefensiveDamageConsumerContractFactory? defensiveContractFactory = null)
    {
        _coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
        _offensiveCalculator = offensiveCalculator ?? new OffensiveDamageCalculator();
        _defensiveCalculator = defensiveCalculator ?? new DefensiveDamageCalculator();
        _offensiveContractFactory = offensiveContractFactory ?? new OffensiveDamageConsumerContractFactory();
        _defensiveContractFactory = defensiveContractFactory ?? new DefensiveDamageConsumerContractFactory();
    }

    public Result<CombatDamageCalculationResult> Calculate(CombatDamageCalculationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var offensiveInput = new OffensiveDamageCalculationInput(
            request.AttackerAttributes,
            request.Components.Select(component => component.Definition));

        var offensiveResult = _offensiveCalculator.Calculate(offensiveInput);

        if (offensiveResult.IsFailure)
            return Result<CombatDamageCalculationResult>.Failure(offensiveResult.Error!);

        var offensiveComponents = offensiveResult.Value.Components.ToDictionary(
            component => component.ComponentKey,
            StringComparer.Ordinal);

        var incoming = request.Components.Select(component =>
        {
            var calculated = offensiveComponents[component.Definition.ComponentKey];
            return new IncomingDamageComponent(
                component.Definition.ComponentKey,
                component.DamageType,
                calculated.FinalPower);
        }).ToArray();

        var defensiveInput = new DefensiveDamageCalculationInput(
            request.DefenderAttributes,
            incoming,
            request.ResistanceProfiles,
            request.DerivedDefenseStatistics);

        var defensiveResult = _defensiveCalculator.Calculate(defensiveInput);

        if (defensiveResult.IsFailure)
            return Result<CombatDamageCalculationResult>.Failure(defensiveResult.Error!);

        // Publish only after every required stage succeeds. A failed defense must
        // not expose a partial attack result to downstream consumers.
        _coordinator.Publish(OffensiveProducerId, _offensiveContractFactory.Create(offensiveResult));
        _coordinator.Publish(DefensiveProducerId, _defensiveContractFactory.Create(defensiveResult));

        return Result<CombatDamageCalculationResult>.Success(
            new CombatDamageCalculationResult(offensiveResult.Value, defensiveResult.Value));
    }
}
