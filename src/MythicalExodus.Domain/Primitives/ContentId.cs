namespace MythicalExodus.Domain.Primitives;

/// <summary>Stable, namespaced identifier for versioned authored content.</summary>
public readonly record struct ContentId
{
    public ContentId(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128)
            throw new ArgumentException("A content identifier must contain between 1 and 128 characters.", nameof(value));

        if (!IsValidValue(value))
            throw new ArgumentException(
                "Content identifiers may contain lowercase ASCII letters, digits, '.', '_' and '-'.",
                nameof(value));

        Value = value;
    }

    public string Value { get; }
    public bool IsValid => !string.IsNullOrEmpty(Value);

    public override string ToString() => Value ?? string.Empty;

    private static bool IsValidValue(string value)
    {
        foreach (var character in value)
        {
            if ((character >= 'a' && character <= 'z') ||
                (character >= '0' && character <= '9') ||
                character is '.' or '_' or '-')
                continue;

            return false;
        }

        return true;
    }
}
