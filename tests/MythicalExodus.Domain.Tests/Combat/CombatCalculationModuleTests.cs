using MythicalExodus.Application.Calculations;
using MythicalExodus.Domain.Calculations;
using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatCalculationModuleTests
{
    [Fact]
    public void Impact_resonance_module_publishes_its_typed_result_contract()
    {
        var coordinator = new CalculationCoordinator();
        var consumer = new ImpactConsumer();
        coordinator.RegisterConsumer("combat.impact.resonance", consumer);

        var module = new ImpactResonanceCalculator(
            new ImpactResonanceParameters(100m, 10m, 20m, 100m));
        var factory = new DelegateCalculationContractFactory<
            ImpactResonanceResult,
            ImpactResonanceConsumerContract>(result => new ImpactResonanceConsumerContract(result));
        var input = new ImpactResonanceInput(
            100m,
            10m,
            0m,
            ImpactGuardKind.NormalBlock,
            new ImpactRecipientProfile(20m, debtCapacity: 100m));

        var result = coordinator.Execute(
            "combat.impact.resonance",
            module,
            input,
            factory,
            shouldPublish: _ => true);

        Assert.InRange(result.CollisionPressure, 99.999999m, 100.000001m);
        Assert.NotNull(consumer.LastCalculation);
        Assert.Equal(result.CollisionPressure, consumer.LastCalculation!.CollisionPressure);
    }

    [Fact]
    public void Energy_affinity_module_does_not_publish_failed_results()
    {
        var coordinator = new CalculationCoordinator();
        var consumer = new AffinityConsumer();
        coordinator.RegisterConsumer("combat.energy.affinity", consumer);

        var factory = new DelegateCalculationContractFactory<
            MythicalExodus.Domain.Primitives.Result<EnergyAffinityResult>,
            EnergyAffinityConsumerContract>(
                result => new EnergyAffinityConsumerContract(result.Value));

        var result = coordinator.Execute(
            "combat.energy.affinity",
            new EnergyAffinityResolver(),
            new EnergyAffinityInput(EnergyType.NaturalEnergy, EnergyType.Aura, 100m),
            factory,
            calculation => calculation.IsSuccess);

        Assert.True(result.IsSuccess);
        Assert.Equal(1.50m, consumer.LastCalculation!.Multiplier);
    }

    private sealed class ImpactConsumer : ICalculationConsumer<ImpactResonanceConsumerContract>
    {
        public string ConsumerId => "impact-result";
        public ImpactResonanceResult? LastCalculation { get; private set; }
        public void Consume(ImpactResonanceConsumerContract contract) => LastCalculation = contract.Calculation;
    }

    private sealed class AffinityConsumer : ICalculationConsumer<EnergyAffinityConsumerContract>
    {
        public string ConsumerId => "affinity-result";
        public EnergyAffinityResult? LastCalculation { get; private set; }
        public void Consume(EnergyAffinityConsumerContract contract) => LastCalculation = contract.Calculation;
    }
}
