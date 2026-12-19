using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Combat;

/// <summary>
/// Player-owned projection of survival resources persisted at an authorized
/// safe-save boundary. Encounter execution metadata is deliberately excluded.
/// </summary>
public sealed record PlayerCombatSurvivalState
{
    public PlayerCombatSurvivalState(
        EntityId playerId,
        CombatantResourceState resources,
        long revision = 0)
    {
        if (playerId.IsEmpty)
            throw new ArgumentException("A survival state requires a valid player identifier.", nameof(playerId));
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentOutOfRangeException.ThrowIfNegative(revision);

        PlayerId = playerId;
        Resources = resources;
        Revision = revision;
    }

    public EntityId PlayerId { get; }
    public CombatantResourceState Resources { get; }
    public long Revision { get; }
}
