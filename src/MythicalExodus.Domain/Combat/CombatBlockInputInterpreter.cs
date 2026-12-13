namespace MythicalExodus.Domain.Combat;

/// <summary>
/// The state of the single Block input for one simulation tick.
/// PressedThisTick represents the activation edge; IsHeld represents the
/// sustained input state. They are intentionally independent.
/// </summary>
public readonly record struct CombatBlockInputFrame(
    bool PressedThisTick,
    bool IsHeld);

/// <summary>An attack-specific, inclusive window on the deterministic tick timeline.</summary>
public sealed record CombatPerfectBlockWindow
{
    public CombatPerfectBlockWindow(long opensAtTick, long closesAtTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(opensAtTick);
        if (closesAtTick < opensAtTick)
            throw new ArgumentOutOfRangeException(nameof(closesAtTick));

        OpensAtTick = opensAtTick;
        ClosesAtTick = closesAtTick;
    }

    public long OpensAtTick { get; }
    public long ClosesAtTick { get; }

    public bool Contains(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        return tick >= OpensAtTick && tick <= ClosesAtTick;
    }
}

/// <summary>
/// Interprets the one Block command without performing contact detection or
/// resolving impact consequences. The impact coordinator remains authoritative
/// for the final response and physical contact.
/// </summary>
public sealed class CombatBlockInputInterpreter
{
    public CombatDefenseResponse Interpret(
        CombatBlockInputFrame input,
        long currentTick,
        CombatPerfectBlockWindow? perfectWindow,
        CombatAttackResponseDefinition attack,
        bool defenderHasShield)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(currentTick);
        ArgumentNullException.ThrowIfNull(attack);

        // A perfect block requires the activation edge on this exact tick.
        // Holding Block across the window never upgrades it to a perfect block.
        if (input.PressedThisTick &&
            perfectWindow is not null &&
            perfectWindow.Contains(currentTick) &&
            attack.AllowsPerfectBlock)
        {
            return CombatDefenseResponse.PerfectBlock;
        }

        // Normal block requires the sustained input state and content approval.
        // Thrusts are the only normal-block case that requires a shield.
        var normalBlockHasRequiredEquipment =
            attack.AttackClass != CombatAttackClass.Thrust || defenderHasShield;

        if (input.IsHeld &&
            attack.AllowsNormalBlock &&
            normalBlockHasRequiredEquipment)
        {
            return CombatDefenseResponse.NormalBlock;
        }

        return CombatDefenseResponse.None;
    }
}
