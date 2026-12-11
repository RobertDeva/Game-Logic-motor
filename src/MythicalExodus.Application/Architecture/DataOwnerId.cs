namespace MythicalExodus.Application.Architecture;

/// <summary>Stable identifier for the subsystem that owns authoritative data.</summary>
public readonly record struct DataOwnerId
{
    public DataOwnerId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim();
    }

    public string Value { get; }
    public bool IsValid => !string.IsNullOrWhiteSpace(Value);

    public override string ToString() => Value ?? string.Empty;
}
