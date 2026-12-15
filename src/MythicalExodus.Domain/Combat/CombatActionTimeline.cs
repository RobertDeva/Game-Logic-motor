using MythicalExodus.Domain.Actions;
using MythicalExodus.Domain.Combat.WeaponArts;

namespace MythicalExodus.Domain.Combat;

/// <summary>The logical phase of an action at a specific simulation tick.</summary>
public enum CombatActionPhase
{
    Startup = 0,
    Active = 1,
    Recovery = 2,
    Completed = 3,
    Cancelled = 4
}

/// <summary>
/// Inclusive interval measured in elapsed ticks from the action's start.
/// Windows are discrete and never depend on wall-clock time.
/// </summary>
public sealed record CombatActionTickWindow
{
    public CombatActionTickWindow(int opensAtTick, int closesAtTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(opensAtTick);
        if (closesAtTick < opensAtTick)
            throw new ArgumentOutOfRangeException(nameof(closesAtTick));
        OpensAtTick = opensAtTick;
        ClosesAtTick = closesAtTick;
    }

    public int OpensAtTick { get; }
    public int ClosesAtTick { get; }

    public bool Contains(int elapsedTicks) =>
        elapsedTicks >= OpensAtTick && elapsedTicks <= ClosesAtTick;
}

/// <summary>
/// Immutable timing contract for one authored combat action. The movement
/// duration includes Startup and Active; Recovery follows it. Active windows
/// control contact opportunities, not the broader Active phase. Non-contact
/// actions may omit hitbox windows and declare their Active phase boundary.
/// </summary>
public sealed class CombatActionTimelineDefinition
{
    private readonly CombatActionTickWindow[] _activeWindows;
    private readonly CombatActionTickWindow[] _cancellationWindows;

    public CombatActionTimelineDefinition(
        ActionId actionId,
        int durationTicks,
        int recoveryTicks,
        IEnumerable<CombatActionTickWindow> activeWindows,
        IEnumerable<CombatActionTickWindow>? cancellationWindows = null,
        int? activePhaseStartsAtTick = null,
        CombatRootMotionProfile? rootMotion = null)
    {
        if (!actionId.IsValid)
            throw new ArgumentException("A valid action identifier is required.", nameof(actionId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationTicks);
        ArgumentOutOfRangeException.ThrowIfNegative(recoveryTicks);
        ArgumentNullException.ThrowIfNull(activeWindows);

        var suppliedActiveWindows = activeWindows.ToArray();
        if (suppliedActiveWindows.Any(window => window is null))
            throw new ArgumentException("Active windows cannot contain null entries.", nameof(activeWindows));
        _activeWindows = suppliedActiveWindows.OrderBy(window => window.OpensAtTick).ToArray();

        if (_activeWindows.Length == 0 && activePhaseStartsAtTick is null)
            throw new ArgumentException(
                "A non-contact action must declare when its Active phase begins.",
                nameof(activePhaseStartsAtTick));

        var phaseStart = activePhaseStartsAtTick ?? _activeWindows[0].OpensAtTick;
        if (phaseStart < 0 || phaseStart >= durationTicks)
            throw new ArgumentOutOfRangeException(nameof(activePhaseStartsAtTick));

        ValidateWindows(_activeWindows, durationTicks, nameof(activeWindows));
        if (_activeWindows.Any(window => window.OpensAtTick < phaseStart))
            throw new ArgumentException(
                "A hitbox window cannot begin before the action's Active phase.",
                nameof(activeWindows));

        var suppliedCancellationWindows = (cancellationWindows ?? []).ToArray();
        if (suppliedCancellationWindows.Any(window => window is null))
            throw new ArgumentException("Cancellation windows cannot contain null entries.", nameof(cancellationWindows));
        _cancellationWindows = suppliedCancellationWindows.OrderBy(window => window.OpensAtTick).ToArray();
        ValidateWindows(_cancellationWindows, durationTicks, nameof(cancellationWindows));

        ActionId = actionId;
        DurationTicks = durationTicks;
        RecoveryTicks = recoveryTicks;
        ActivePhaseStartsAtTick = phaseStart;
        if (rootMotion is not null && rootMotion.DurationTicks > durationTicks)
            throw new ArgumentOutOfRangeException(nameof(rootMotion), "Root motion cannot outlast the action movement phase.");
        RootMotion = rootMotion;
        ActiveWindows = Array.AsReadOnly(_activeWindows);
        CancellationWindows = Array.AsReadOnly(_cancellationWindows);
    }

    public ActionId ActionId { get; }
    public int DurationTicks { get; }
    public int RecoveryTicks { get; }
    public int ActivePhaseStartsAtTick { get; }
    public CombatRootMotionProfile? RootMotion { get; }
    public int TotalTicks => checked(DurationTicks + RecoveryTicks);
    public IReadOnlyList<CombatActionTickWindow> ActiveWindows { get; }
    public IReadOnlyList<CombatActionTickWindow> CancellationWindows { get; }

    /// <summary>
    /// Adapts the approved weapon-art content to the shared timeline. Cancellation
    /// windows remain empty until authored values are approved; none are inferred.
    /// </summary>
    public static CombatActionTimelineDefinition FromWeaponArtMovement(
        WeaponArtMovement movement,
        IEnumerable<CombatActionTickWindow>? cancellationWindows = null)
    {
        ArgumentNullException.ThrowIfNull(movement);

        var activeWindows = movement.ActiveWindows.Select(window =>
        {
            var start = ToTick(window.Start, movement.DurationTicks);
            var end = ToTick(window.End, movement.DurationTicks);
            return new CombatActionTickWindow(start, Math.Max(start, end));
        }).ToArray();

        return new CombatActionTimelineDefinition(
            new ActionId(movement.Id),
            movement.DurationTicks,
            movement.RecoveryTicks,
            activeWindows,
            cancellationWindows);
    }

    private static int ToTick(decimal normalizedTime, int durationTicks)
    {
        var tick = (int)Math.Round(
            normalizedTime * durationTicks,
            MidpointRounding.AwayFromZero);
        return Math.Clamp(tick, 0, durationTicks - 1);
    }

    private static void ValidateWindows(
        IReadOnlyList<CombatActionTickWindow> windows,
        int durationTicks,
        string parameterName)
    {
        for (var index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            if (window.OpensAtTick >= durationTicks || window.ClosesAtTick >= durationTicks)
                throw new ArgumentOutOfRangeException(parameterName, "Every window must be inside the action movement duration.");

            if (index > 0 && windows[index - 1].ClosesAtTick >= window.OpensAtTick)
                throw new ArgumentException("Windows must not overlap.", parameterName);
        }
    }
}

/// <summary>
/// Combat-specific execution projection derived from the shared action runtime.
/// It exposes hitbox-window state to combat consumers but is not the canonical
/// owner of the action clock or active execution lifecycle.
/// </summary>
public sealed record CombatActionExecution
{
    private CombatActionExecution(
        CombatActionTimelineDefinition definition,
        long startedAtTick,
        long currentTick,
        bool isCancelled)
    {
        Definition = definition;
        StartedAtTick = startedAtTick;
        CurrentTick = currentTick;
        IsCancelled = isCancelled;
    }

    public CombatActionTimelineDefinition Definition { get; }
    public long StartedAtTick { get; }
    public long CurrentTick { get; }
    public bool IsCancelled { get; }
    public int ElapsedTicks => checked((int)(CurrentTick - StartedAtTick));
    public CombatActionPhase Phase => GetPhase(CurrentTick);
    public bool IsHitboxActive => IsActiveAt(CurrentTick);

    public static CombatActionExecution Start(
        CombatActionTimelineDefinition definition,
        long currentTick)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentOutOfRangeException.ThrowIfNegative(currentTick);
        return new CombatActionExecution(definition, currentTick, currentTick, false);
    }

    public CombatActionExecution AdvanceTo(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        if (IsCancelled)
            throw new InvalidOperationException("A cancelled action cannot be advanced.");
        if (tick < CurrentTick)
            throw new ArgumentOutOfRangeException(nameof(tick), "An action timeline cannot move backwards.");

        return new CombatActionExecution(Definition, StartedAtTick, tick, false);
    }

    public bool IsCancellableAt(long tick)
    {
        if (IsCancelled || tick < CurrentTick || GetPhase(tick) is not (CombatActionPhase.Startup or CombatActionPhase.Active))
            return false;

        var elapsed = checked((int)(tick - StartedAtTick));
        return Definition.CancellationWindows.Any(window => window.Contains(elapsed));
    }

    public bool TryCancelAt(long tick, out CombatActionExecution? cancelled)
    {
        if (!IsCancellableAt(tick))
        {
            cancelled = null;
            return false;
        }

        cancelled = new CombatActionExecution(Definition, StartedAtTick, tick, true);
        return true;
    }

    private CombatActionPhase GetPhase(long tick)
    {
        if (IsCancelled)
            return CombatActionPhase.Cancelled;

        var elapsed = tick - StartedAtTick;
        if (elapsed >= Definition.TotalTicks)
            return CombatActionPhase.Completed;
        if (elapsed >= Definition.DurationTicks)
            return CombatActionPhase.Recovery;

        return elapsed < Definition.ActivePhaseStartsAtTick
            ? CombatActionPhase.Startup
            : CombatActionPhase.Active;
    }

    private bool IsActiveAt(long tick)
    {
        if (GetPhase(tick) != CombatActionPhase.Active || Definition.ActiveWindows.Count == 0)
            return false;

        var elapsed = checked((int)(tick - StartedAtTick));
        return Definition.ActiveWindows.Any(window => window.Contains(elapsed));
    }
}
