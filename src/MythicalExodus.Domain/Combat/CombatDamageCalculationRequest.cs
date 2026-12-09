using MythicalExodus.Domain.Characters;

namespace MythicalExodus.Domain.Combat;

/// <summary>
/// A content-defined attack component pairs its offensive definition with the
/// damage channel used by the defensive subsystem.
/// </summary>
public sealed record CombatAttackDamageComponent
{
    public CombatAttackDamageComponent(
        DamageTypeId damageType,
        OffensiveDamageComponentDefinition definition,
        bool isPhysical = false,
        EnergyType? attackerEnergy = null,
        EnergyType? defenderEnergy = null,
        bool criticalHitConfirmed = false,
        bool isContextualCounterattack = false)
    {
        if (!damageType.IsValid)
            throw new ArgumentException("A valid damage type is required.", nameof(damageType));
        if (attackerEnergy.HasValue != defenderEnergy.HasValue)
            throw new ArgumentException("Both attacker and defender energy types must be supplied together.");
        if (attackerEnergy.HasValue && (!Enum.IsDefined(attackerEnergy.Value) || !Enum.IsDefined(defenderEnergy!.Value)))
            throw new ArgumentOutOfRangeException(nameof(attackerEnergy), "Energy affinity types must be defined.");

        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        DamageType = damageType;
        IsPhysical = isPhysical;
        AttackerEnergy = attackerEnergy;
        DefenderEnergy = defenderEnergy;
        CriticalHitConfirmed = criticalHitConfirmed;
        IsContextualCounterattack = isContextualCounterattack;
    }

    public DamageTypeId DamageType { get; }
    public OffensiveDamageComponentDefinition Definition { get; }
    public bool IsPhysical { get; }
    public EnergyType? AttackerEnergy { get; }
    public EnergyType? DefenderEnergy { get; }
    /// <summary>Set only after an upstream critical-chance resolver has confirmed the hit.</summary>
    public bool CriticalHitConfirmed { get; }
    /// <summary>Set only after the contextual counterattack window has been validated.</summary>
    public bool IsContextualCounterattack { get; }
}

/// <summary>Immutable request for the ordered offensive-then-defensive damage workflow.</summary>
public sealed class CombatDamageCalculationRequest
{
    private readonly CombatAttackDamageComponent[] _components;
    private readonly IReadOnlyList<CombatAttackDamageComponent> _readOnlyComponents;
    private readonly IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> _resistanceProfiles;

    public CombatDamageCalculationRequest(
        CharacterAttributes attackerAttributes,
        CharacterAttributes defenderAttributes,
        IEnumerable<CombatAttackDamageComponent> components,
        IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> resistanceProfiles,
        MythicalExodus.Domain.Statistics.DefenseStatisticsContract? derivedDefenseStatistics = null)
    {
        AttackerAttributes = attackerAttributes ?? throw new ArgumentNullException(nameof(attackerAttributes));
        DefenderAttributes = defenderAttributes ?? throw new ArgumentNullException(nameof(defenderAttributes));
        ArgumentNullException.ThrowIfNull(components);
        ArgumentNullException.ThrowIfNull(resistanceProfiles);

        _components = components.ToArray();
        _readOnlyComponents = Array.AsReadOnly(_components);
        _resistanceProfiles = new System.Collections.ObjectModel.ReadOnlyDictionary<DamageTypeId, DamageResistanceProfile>(
            new Dictionary<DamageTypeId, DamageResistanceProfile>(resistanceProfiles));
        DerivedDefenseStatistics = derivedDefenseStatistics;
    }

    public CharacterAttributes AttackerAttributes { get; }
    public CharacterAttributes DefenderAttributes { get; }
    public IReadOnlyList<CombatAttackDamageComponent> Components => _readOnlyComponents;
    public IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> ResistanceProfiles => _resistanceProfiles;
    public MythicalExodus.Domain.Statistics.DefenseStatisticsContract? DerivedDefenseStatistics { get; }
}

/// <summary>Combined result of the ordered offensive and defensive calculation stages.</summary>
public sealed record CombatDamageCalculationResult(
    OffensiveDamageCalculationResult Offense,
    DefensiveDamageCalculationResult Defense);
