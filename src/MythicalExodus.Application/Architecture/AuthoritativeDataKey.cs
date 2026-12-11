namespace MythicalExodus.Application.Architecture;

/// <summary>Stable path-like identifier for one authoritative piece of state.</summary>
public readonly record struct AuthoritativeDataKey
{
    public AuthoritativeDataKey(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim();
    }

    public string Value { get; }
    public bool IsValid => !string.IsNullOrWhiteSpace(Value);

    public override string ToString() => Value ?? string.Empty;
}
