namespace MythicalExodus.Application.Architecture;

/// <summary>Declares the single authoritative owner of a data key.</summary>
public sealed class DataOwnershipDefinition
{
    public DataOwnershipDefinition(
        AuthoritativeDataKey dataKey,
        DataOwnerId owner,
        string description)
    {
        if (!dataKey.IsValid)
            throw new ArgumentException("A valid data key is required.", nameof(dataKey));
        if (!owner.IsValid)
            throw new ArgumentException("A valid owner identifier is required.", nameof(owner));
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        DataKey = dataKey;
        Owner = owner;
        Description = description.Trim();
    }

    public AuthoritativeDataKey DataKey { get; }
    public DataOwnerId Owner { get; }
    public string Description { get; }
}
