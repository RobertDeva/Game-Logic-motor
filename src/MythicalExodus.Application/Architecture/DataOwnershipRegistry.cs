namespace MythicalExodus.Application.Architecture;

/// <summary>
/// Immutable registry that rejects ambiguous ownership. It is architectural metadata,
/// not a replacement for each domain's command/API boundary.
/// </summary>
public sealed class DataOwnershipRegistry
{
    private readonly IReadOnlyDictionary<AuthoritativeDataKey, DataOwnershipDefinition> _definitions;

    public DataOwnershipRegistry(IEnumerable<DataOwnershipDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        var indexed = new Dictionary<AuthoritativeDataKey, DataOwnershipDefinition>();
        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition);
            if (!indexed.TryAdd(definition.DataKey, definition))
                throw new ArgumentException(
                    $"Authoritative data key '{definition.DataKey}' has more than one ownership declaration.",
                    nameof(definitions));
        }

        _definitions = new System.Collections.ObjectModel.ReadOnlyDictionary<AuthoritativeDataKey, DataOwnershipDefinition>(indexed);
    }

    public IReadOnlyList<DataOwnershipDefinition> Definitions =>
        Array.AsReadOnly(_definitions.Values
            .OrderBy(item => item.DataKey.Value, StringComparer.Ordinal)
            .ToArray());

    public bool TryGetOwner(AuthoritativeDataKey key, out DataOwnerId owner)
    {
        if (_definitions.TryGetValue(key, out var definition))
        {
            owner = definition.Owner;
            return true;
        }

        owner = default;
        return false;
    }

    public DataOwnerId GetOwner(AuthoritativeDataKey key) =>
        TryGetOwner(key, out var owner)
            ? owner
            : throw new KeyNotFoundException($"No authoritative owner is registered for '{key}'.");
}
