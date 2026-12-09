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
        OffensiveDamageComponentDefinition definition)
    {
        if (!damageType.IsValid)
            throw new ArgumentException("A valid damage type is required.", nameof(damageType));
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        DamageType = damageType;
    }

    public DamageTypeId DamageType { get; }
    public OffensiveDamageComponentDefinition Definition { get; }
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
        IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> resistanceProfiles)
    {
        AttackerAttributes = attackerAttributes ?? throw new ArgumentNullException(nameof(attackerAttributes));
        DefenderAttributes = defenderAttributes ?? throw new ArgumentNullException(nameof(defenderAttributes));
        ArgumentNullException.ThrowIfNull(components);
        ArgumentNullException.ThrowIfNull(resistanceProfiles);

        _components = components.ToArray();
        _readOnlyComponents = Array.AsReadOnly(_components);
        _resistanceProfiles = new System.Collections.ObjectModel.ReadOnlyDictionary<DamageTypeId, DamageResistanceProfile>(
            new Dictionary<DamageTypeId, DamageResistanceProfile>(resistanceProfiles));
    }

    public CharacterAttributes AttackerAttributes { get; }
    public CharacterAttributes DefenderAttributes { get; }
    public IReadOnlyList<CombatAttackDamageComponent> Components => _readOnlyComponents;
    public IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> ResistanceProfiles => _resistanceProfiles;
}

/// <summary>Combined result of the ordered offensive and defensive calculation stages.</summary>
public sealed record CombatDamageCalculationResult(
    OffensiveDamageCalculationResult Offense,
    DefensiveDamageCalculationResult Defense);
