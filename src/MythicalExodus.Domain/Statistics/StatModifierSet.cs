namespace MythicalExodus.Domain.Statistics;

/// <summary>
/// Immutable collection of modifier descriptions owned by another domain.
/// This collection does not evaluate operations or decide stacking/ordering policy.
/// </summary>
public sealed class StatModifierSet
{
    private readonly IReadOnlyList<StatModifier> _modifiers;

    public static StatModifierSet Empty { get; } = new(Array.Empty<StatModifier>());

    public StatModifierSet(IEnumerable<StatModifier> modifiers)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        var materialized = modifiers.ToArray();
        if (materialized.Any(modifier => modifier is null))
            throw new ArgumentException("A modifier set cannot contain null entries.", nameof(modifiers));
        if (materialized.Select(modifier => modifier.Id).Distinct().Count() != materialized.Length)
            throw new ArgumentException("Modifier identifiers must be unique within a set.", nameof(modifiers));

        // Stable storage order only. This is not an evaluation order.
        _modifiers = Array.AsReadOnly(materialized
            .OrderBy(modifier => modifier.Id.Value)
            .ToArray());
    }

    public IReadOnlyList<StatModifier> Modifiers => _modifiers;
}
