namespace MythicalExodus.SaveSystem.Contracts;

/// <summary>Stable identifier for one player-visible save slot.</summary>
public readonly record struct SaveSlotId
{
    public string Value { get; }

    public SaveSlotId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A save slot identifier is required.", nameof(value));

        Value = value.Trim();
    }

    public override string ToString() => Value;
}
