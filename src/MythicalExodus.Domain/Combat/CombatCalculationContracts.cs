using MythicalExodus.Domain.Calculations;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Combat;

/// <summary>Version boundary for combat calculation consumer contracts.</summary>
public static class CombatCalculationContractVersion
{
    public const string V1 = "CombatCalculationConsumerContracts.V1";
}

/// <summary>Offensive calculation output exposed to consumers that need the attack breakdown.</summary>
public sealed record OffensiveDamageConsumerContract(
    OffensiveDamageCalculationResult Calculation) : ICalculationConsumerContract
{
    public string ContractVersion => CombatCalculationContractVersion.V1;
}

/// <summary>Defensive calculation output exposed to consumers that need the mitigation breakdown.</summary>
public sealed record DefensiveDamageConsumerContract(
    DefensiveDamageCalculationResult Calculation) : ICalculationConsumerContract
{
    public string ContractVersion => CombatCalculationContractVersion.V1;
}

/// <summary>Builds an offensive consumer contract after a successful calculation.</summary>
public sealed class OffensiveDamageConsumerContractFactory
    : ICalculationContractFactory<Result<OffensiveDamageCalculationResult>, OffensiveDamageConsumerContract>
{
    public OffensiveDamageConsumerContract Create(Result<OffensiveDamageCalculationResult> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsFailure)
            throw new InvalidOperationException("A failed offensive calculation cannot produce a consumer contract.");

        return new OffensiveDamageConsumerContract(result.Value);
    }
}

/// <summary>Builds a defensive consumer contract after a successful calculation.</summary>
public sealed class DefensiveDamageConsumerContractFactory
    : ICalculationContractFactory<Result<DefensiveDamageCalculationResult>, DefensiveDamageConsumerContract>
{
    public DefensiveDamageConsumerContract Create(Result<DefensiveDamageCalculationResult> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsFailure)
            throw new InvalidOperationException("A failed defensive calculation cannot produce a consumer contract.");

        return new DefensiveDamageConsumerContract(result.Value);
    }
}
