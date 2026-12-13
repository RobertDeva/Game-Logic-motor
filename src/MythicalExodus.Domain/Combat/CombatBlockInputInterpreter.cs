namespace MythicalExodus.Domain.Combat;

/// <summary>
/// The state of the single Block input for one simulation tick.
/// PressedThisTick is the activation edge; IsHeld is the sustained input state.
/// </summary>
public readonly record struct CombatBlockInputFrame(
    bool PressedThisTick,
    bool IsHeld);

/// <summary>
/// Input intent retained by the action runtime until the impact is resolved.
/// Starting/maintaining the Block action is independent of attack compatibility.
/// </summary>
public readonly record struct CombatBlockInputIntent(
    bool StartActionRequested,
    bool IsHeld,
    bool WasActivatedInsidePerfectWindow);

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
/// Translates the single Block input into an action intent. It deliberately
/// does not inspect the incoming attack or equipment: those determine impact
/// compatibility, not whether the player may start the Block action.
/// </summary>
public sealed class CombatBlockInputInterpreter
{
    public CombatBlockInputIntent Interpret(
        CombatBlockInputFrame input,
        long currentTick,
        CombatPerfectBlockWindow? perfectWindow)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(currentTick);

        var wasActivatedInsidePerfectWindow =
            input.PressedThisTick &&
            perfectWindow is not null &&
            perfectWindow.Contains(currentTick);

        return new CombatBlockInputIntent(
            StartActionRequested: input.PressedThisTick || input.IsHeld,
            IsHeld: input.IsHeld,
            WasActivatedInsidePerfectWindow: wasActivatedInsidePerfectWindow);
    }
}

/// <summary>
/// Resolves whether an already-started Block action is an effective response
/// to the attack at the instant of contact. Action validity is not affected
/// when the response is incompatible.
/// </summary>
public sealed class CombatDefenseResponseResolver
{
    public CombatDefenseResponse ResolveAtImpact(
        CombatBlockInputIntent blockIntent,
        bool blockIsActiveAtImpact,
        CombatAttackResponseDefinition attack,
        bool defenderHasShield)
    {
        ArgumentNullException.ThrowIfNull(attack);

        if (blockIntent.WasActivatedInsidePerfectWindow && attack.AllowsPerfectBlock)
            return CombatDefenseResponse.PerfectBlock;

        var normalBlockHasRequiredEquipment =
            attack.AttackClass != CombatAttackClass.Thrust || defenderHasShield;

        if (blockIntent.IsHeld &&
            blockIsActiveAtImpact &&
            attack.AllowsNormalBlock &&
            normalBlockHasRequiredEquipment)
        {
            return CombatDefenseResponse.NormalBlock;
        }

        return CombatDefenseResponse.None;
    }
}
