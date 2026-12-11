namespace MythicalExodus.Application.Architecture;

/// <summary>
/// Runtime assertion for the declared owner of authoritative data. This guard
/// verifies architectural contracts; actual mutation remains encapsulated by the
/// owning domain entity or repository interface.
/// </summary>
public sealed class DataOwnershipGuard
{
    private readonly DataOwnershipRegistry _registry;

    public DataOwnershipGuard(DataOwnershipRegistry registry) =>
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));

    public void EnsureOwner(AuthoritativeDataKey key, DataOwnerId expectedOwner)
    {
        var actualOwner = _registry.GetOwner(key);
        if (actualOwner != expectedOwner)
        {
            throw new InvalidOperationException(
                $"Authoritative data '{key}' belongs to '{actualOwner}', not '{expectedOwner}'.");
        }
    }
}
