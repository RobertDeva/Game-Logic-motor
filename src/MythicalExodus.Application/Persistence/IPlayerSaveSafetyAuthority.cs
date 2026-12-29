namespace MythicalExodus.Application.Persistence;

/// <summary>
/// Authoritative host decision for player-resumable saves. The implementation must
/// consult encounter lifecycle and world/player safety state; scheduler emptiness or
/// the absence of pending simulation phases is not sufficient evidence.
/// </summary>
public interface IPlayerSaveSafetyAuthority
{
    PlayerSaveAuthorizationDecision EvaluateCombatCompletion();

    PlayerSaveAuthorizationDecision EvaluateRestSave();
}

/// <summary>Explicit allow/deny result returned by the host-owned save-safety authority.</summary>
public sealed record PlayerSaveAuthorizationDecision(bool IsAuthorized, string? Reason)
{
    public static PlayerSaveAuthorizationDecision Authorized() => new(true, null);

    public static PlayerSaveAuthorizationDecision Rejected(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(false, reason.Trim());
    }
}
