namespace MythicalExodus.Application.Architecture;

/// <summary>
/// Ownership declarations for state that already has a concrete authoritative owner.
/// Future domains are added only when their owning subsystem is implemented.
/// </summary>
public static class CurrentDataOwnershipCatalog
{
    public static DataOwnershipGuard CreateGuard() => new(Create());

    public static DataOwnershipRegistry Create() =>
        new([
            new(
                new AuthoritativeDataKey("character.identity"),
                new DataOwnerId("PlayerCharacter"),
                "Stable identity of the player character."),
            new(
                new AuthoritativeDataKey("character.class"),
                new DataOwnerId("PlayerCharacter"),
                "Permanent player class identity."),
            new(
                new AuthoritativeDataKey("character.attributes"),
                new DataOwnerId("PlayerCharacter"),
                "Current permanent primary attributes."),
            new(
                new AuthoritativeDataKey("character.lifecycle"),
                new DataOwnerId("PlayerCharacter"),
                "Active/retired lifecycle state of the player character."),
            new(
                new AuthoritativeDataKey("combat.participation"),
                new DataOwnerId("ICombatTemporalStateStore"),
                "Whether a persisted combatant participates in the active encounter."),
            new(
                new AuthoritativeDataKey("combat.vitality"),
                new DataOwnerId("ICombatTemporalStateStore"),
                "Current segmented Vitality during combat."),
            new(
                new AuthoritativeDataKey("combat.posture"),
                new DataOwnerId("ICombatTemporalStateStore"),
                "Current Posture resource during combat."),
            new(
                new AuthoritativeDataKey("combat.impact-debt"),
                new DataOwnerId("ICombatTemporalStateStore"),
                "Current Impact Debt and temporal pressure metadata."),
            new(
                new AuthoritativeDataKey("combat.logical-time"),
                new DataOwnerId("ICombatTemporalStateStore"),
                "Persisted logical combat-time checkpoint."),
            new(
                new AuthoritativeDataKey("economy.souls"),
                new DataOwnerId("SoulWallet"),
                "Authoritative progression-currency balance and revision."),
            new(
                new AuthoritativeDataKey("player.energy"),
                new DataOwnerId("PlayerEnergyState"),
                "Current and maximum player energy pools with unlock state and revision.")
        ]);
}
