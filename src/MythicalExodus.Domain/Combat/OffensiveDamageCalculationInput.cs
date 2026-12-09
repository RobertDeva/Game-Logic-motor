using MythicalExodus.Domain.Characters;

namespace MythicalExodus.Domain.Combat;

/// <summary>Immutable input envelope for the offensive damage calculation module.</summary>
public sealed class OffensiveDamageCalculationInput
{
    private readonly OffensiveDamageComponentDefinition[] _components;
    private readonly IReadOnlyList<OffensiveDamageComponentDefinition> _readOnlyComponents;

    public OffensiveDamageCalculationInput(
        CharacterAttributes attributes,
        IEnumerable<OffensiveDamageComponentDefinition> components)
    {
        Attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
        ArgumentNullException.ThrowIfNull(components);

        _components = components.ToArray();
        _readOnlyComponents = Array.AsReadOnly(_components);
    }

    public CharacterAttributes Attributes { get; }
    public IReadOnlyList<OffensiveDamageComponentDefinition> Components => _readOnlyComponents;
}
