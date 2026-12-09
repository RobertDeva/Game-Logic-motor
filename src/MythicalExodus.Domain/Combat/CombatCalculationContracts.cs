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

/// <summary>Structural impact and debt result for posture/impact consumers.</summary>
public sealed record ImpactResonanceConsumerContract(
    ImpactResonanceResult Calculation) : ICalculationConsumerContract
{
    public string ContractVersion => CombatCalculationContractVersion.V1;
}

/// <summary>Generic posture-pressure calculation output for its downstream consumer.</summary>
public sealed record PosturePressureConsumerContract(
    PosturePressureCalculationResult Calculation) : ICalculationConsumerContract
{
    public string ContractVersion => CombatCalculationContractVersion.V1;
}

/// <summary>Direct Vitality-to-Posture conversion output.</summary>
public sealed record VitalityPostureConversionConsumerContract(
    decimal PosturePressure) : ICalculationConsumerContract
{
    public string ContractVersion => CombatCalculationContractVersion.V1;
}

/// <summary>Posture recovery calculation output; application remains a separate operation.</summary>
public sealed record PostureRecoveryConsumerContract(
    PostureRecoveryCalculationResult Calculation) : ICalculationConsumerContract
{
    public string ContractVersion => CombatCalculationContractVersion.V1;
}

/// <summary>Energy affinity result before any resource application.</summary>
public sealed record EnergyAffinityConsumerContract(
    EnergyAffinityResult Calculation) : ICalculationConsumerContract
{
    public string ContractVersion => CombatCalculationContractVersion.V1;
}

/// <summary>One combatant's authoritative post-impact state, including structural memory.</summary>
public sealed record CombatantStateUpdatedConsumerContract(
    MythicalExodus.Domain.Primitives.EntityId EntityId,
    CombatantRole Role,
    CombatantResourceState Resources,
    decimal ImpactDebt,
    bool MuertebenditaEligible,
    CombatImpactResult Impact) : ICalculationConsumerContract
{
    public string ContractVersion => CombatCalculationContractVersion.V1;
}

/// <summary>Complete resolved impact published to downstream combat systems.</summary>
public sealed record CombatImpactResolvedConsumerContract(
    CombatImpactResolutionResult Resolution) : ICalculationConsumerContract
{
    public string ContractVersion => CombatCalculationContractVersion.V1;
}
