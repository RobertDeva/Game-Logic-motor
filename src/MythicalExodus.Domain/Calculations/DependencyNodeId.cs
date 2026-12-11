namespace MythicalExodus.Domain.Calculations;

/// <summary>Stable identifier for an input or derived node in a dependency graph.</summary>
public readonly record struct DependencyNodeId
{
    public DependencyNodeId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim();
    }

    public string Value { get; }
    public bool IsValid => !string.IsNullOrWhiteSpace(Value);

    public override string ToString() => Value ?? string.Empty;
}
