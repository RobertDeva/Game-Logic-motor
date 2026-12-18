using MythicalExodus.Domain.Economy;

namespace MythicalExodus.Application.Economy;

/// <summary>
/// Host-owned verifier for reward facts. Implementations must validate the receipt
/// against authoritative combat, exploration, service, commerce or achievement
/// results; a caller-created receipt is only a claim, never proof of earning.
/// </summary>
public interface ISoulRewardAuthority
{
    SoulRewardAuthorizationDecision Evaluate(SoulRewardReceipt receipt);
}

public sealed record SoulRewardAuthorizationDecision(
    bool IsAuthorized,
    string? Reason,
    Guid? CanonicalRewardEventId)
{
    public static SoulRewardAuthorizationDecision Authorized(Guid canonicalRewardEventId)
    {
        if (canonicalRewardEventId == Guid.Empty)
            throw new ArgumentException("A canonical reward-event identifier is required.", nameof(canonicalRewardEventId));
        return new(true, null, canonicalRewardEventId);
    }

    public static SoulRewardAuthorizationDecision Rejected(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(false, reason.Trim(), null);
    }
}
