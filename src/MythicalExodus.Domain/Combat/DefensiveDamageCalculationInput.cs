using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Domain.Combat;

/// <summary>Immutable input envelope for the defensive damage calculation module.</summary>
public sealed class DefensiveDamageCalculationInput
{
    private readonly IncomingDamageComponent[] _components;
    private readonly IReadOnlyList<IncomingDamageComponent> _readOnlyComponents;
    private readonly IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> _resistanceProfiles;

    public DefensiveDamageCalculationInput(
        CharacterAttributes defenderAttributes,
        IEnumerable<IncomingDamageComponent> incomingComponents,
        IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> resistanceProfiles,
        DefenseStatisticsContract? derivedDefenseStatistics = null)
    {
        DefenderAttributes = defenderAttributes ?? throw new ArgumentNullException(nameof(defenderAttributes));
        ArgumentNullException.ThrowIfNull(incomingComponents);
        ArgumentNullException.ThrowIfNull(resistanceProfiles);

        _components = incomingComponents.ToArray();
        _readOnlyComponents = Array.AsReadOnly(_components);
        _resistanceProfiles = new System.Collections.ObjectModel.ReadOnlyDictionary<DamageTypeId, DamageResistanceProfile>(
            new Dictionary<DamageTypeId, DamageResistanceProfile>(resistanceProfiles));
        DerivedDefenseStatistics = derivedDefenseStatistics;
    }

    public CharacterAttributes DefenderAttributes { get; }
    public IReadOnlyList<IncomingDamageComponent> IncomingComponents => _readOnlyComponents;
    public IReadOnlyDictionary<DamageTypeId, DamageResistanceProfile> ResistanceProfiles => _resistanceProfiles;
    public DefenseStatisticsContract? DerivedDefenseStatistics { get; }
}
