using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Resources;

namespace MythicalExodus.Application.Resources;

/// <summary>
/// Host-owned authority for energy transitions that depend on world or mission facts.
/// Implementations must query authoritative state rather than accept caller assertions.
/// </summary>
public interface IPlayerEnergyMutationAuthority
{
    PlayerEnergyMutationAuthorizationDecision EvaluateRestRestore(EntityId playerId);
    PlayerEnergyMutationAuthorizationDecision EvaluateSpecializationUnlock(EntityId playerId, PlayerEnergyType energy);
}

/// <summary>Allow/deny decision returned by the trusted host energy authority.</summary>
public sealed record PlayerEnergyMutationAuthorizationDecision(bool IsAuthorized, string? Reason)
{
    public static PlayerEnergyMutationAuthorizationDecision Authorized() => new(true, null);

    public static PlayerEnergyMutationAuthorizationDecision Rejected(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(false, reason.Trim());
    }
}
