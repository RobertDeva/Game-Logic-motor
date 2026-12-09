using MythicalExodus.Application.Calculations;
using MythicalExodus.Domain.Calculations;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Combat;

namespace MythicalExodus.Domain.Tests.Combat;

public sealed class CombatDamageCalculationCoordinatorTests
{
    [Fact]
    public void Offensive_result_flows_into_defense_and_each_stage_publishes_its_own_contract()
    {
        var calculationCoordinator = new CalculationCoordinator();
        var offenseConsumer = new OffensiveConsumer();
        var defenseConsumer = new DefensiveConsumer();
        calculationCoordinator.RegisterConsumer(
            CombatDamageCalculationCoordinator.OffensiveProducerId,
            offenseConsumer);
        calculationCoordinator.RegisterConsumer(
            CombatDamageCalculationCoordinator.DefensiveProducerId,
            defenseConsumer);

        var coordinator = new CombatDamageCalculationCoordinator(calculationCoordinator);
        var physical = new DamageTypeId("physical");
        var component = new OffensiveDamageComponentDefinition(
            "weapon", 100m,
            [new AttributeScalingCoefficient(CharacterAttribute.Strength, 0.5m)]);
        var request = new CombatDamageCalculationRequest(
            attackerAttributes: new CharacterAttributes(1, 99, 1, 1, 1, 1, 1, 1),
            defenderAttributes: new CharacterAttributes(1, 1, 1, 1, 1, 1, 1, 1),
            components: [new CombatAttackDamageComponent(physical, component)],
            resistanceProfiles: new Dictionary<DamageTypeId, DamageResistanceProfile>
            {
                [physical] = new DamageResistanceProfile(
                    physical, flatDefense: 20m, statResistanceCap: 0m,
                    equipmentResistance: 0m, stateResistance: 0m,
                    minimumTotalResistance: 0m, maximumTotalResistance: 1m,
                    vulnerabilityMultiplier: 1m)
            });

        var result = coordinator.Calculate(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(150m, result.Value.Offense.TotalPower);
        Assert.Equal(130m, result.Value.Defense.TotalDamage);
        Assert.Equal(150m, offenseConsumer.LastCalculation!.TotalPower);
        Assert.Equal(130m, defenseConsumer.LastCalculation!.TotalDamage);
    }

    [Fact]
    public void Failed_defense_does_not_publish_a_defensive_contract()
    {
        var calculationCoordinator = new CalculationCoordinator();
        var offenseConsumer = new OffensiveConsumer();
        var defenseConsumer = new DefensiveConsumer();
        calculationCoordinator.RegisterConsumer(
            CombatDamageCalculationCoordinator.OffensiveProducerId,
            offenseConsumer);
        calculationCoordinator.RegisterConsumer(
            CombatDamageCalculationCoordinator.DefensiveProducerId,
            defenseConsumer);

        var coordinator = new CombatDamageCalculationCoordinator(calculationCoordinator);
        var physical = new DamageTypeId("physical");
        var request = new CombatDamageCalculationRequest(
            new CharacterAttributes(1, 1, 1, 1, 1, 1, 1, 1),
            new CharacterAttributes(1, 1, 1, 1, 1, 1, 1, 1),
            [new CombatAttackDamageComponent(
                physical,
                new OffensiveDamageComponentDefinition("weapon", 10m, []))],
            new Dictionary<DamageTypeId, DamageResistanceProfile>());

        var result = coordinator.Calculate(request);

        Assert.True(result.IsFailure);
        Assert.NotNull(offenseConsumer.LastCalculation);
        Assert.Null(defenseConsumer.LastCalculation);
    }

    private sealed class OffensiveConsumer : ICalculationConsumer<OffensiveDamageConsumerContract>
    {
        public string ConsumerId => "offensive-breakdown";
        public OffensiveDamageCalculationResult? LastCalculation { get; private set; }
        public void Consume(OffensiveDamageConsumerContract contract) => LastCalculation = contract.Calculation;
    }

    private sealed class DefensiveConsumer : ICalculationConsumer<DefensiveDamageConsumerContract>
    {
        public string ConsumerId => "defensive-breakdown";
        public DefensiveDamageCalculationResult? LastCalculation { get; private set; }
        public void Consume(DefensiveDamageConsumerContract contract) => LastCalculation = contract.Calculation;
    }
}
