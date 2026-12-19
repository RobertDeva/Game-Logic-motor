using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

public sealed record CombatSpatialEntitySnapshot(
    Guid CombatantId, decimal X, decimal Y, decimal Z,
    decimal FacingX, decimal FacingZ, decimal VelocityX, decimal VelocityY, decimal VelocityZ);
public sealed record CombatSpatialSimulationSnapshot(
    long CurrentTick,
    IReadOnlyList<CombatSpatialEntitySnapshot> CurrentStates,
    IReadOnlyList<CombatSpatialEntitySnapshot> PreviousStates);

/// <summary>
/// Applies continuous directional movement and authored root motion on logical ticks.
/// Continuous movement input is transient host input; it is not part of a durable snapshot.
/// Root motion takes precedence while an authored root-motion action is active.
/// </summary>
public sealed class CombatSpatialSimulation
{
    private readonly Dictionary<EntityId, CombatantSpatialState> _states = [];
    private readonly Dictionary<EntityId, CombatantSpatialState> _previousStates = [];
    private readonly Dictionary<EntityId, CombatContinuousMovementInput> _movementInputs = [];
    private long _currentTick;

    public CombatSpatialSimulation(long initialTick = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialTick);
        _currentTick = initialTick;
    }

    public event Action? StateChanged;
    private Func<bool>? _externalMutationAllowed;

    public void SetExternalMutationGuard(Func<bool> isAllowed) =>
        _externalMutationAllowed = isAllowed ?? throw new ArgumentNullException(nameof(isAllowed));

    private void EnsureExternalMutationAllowed()
    {
        if (_externalMutationAllowed is not null && !_externalMutationAllowed())
            throw new InvalidOperationException("Spatial state is locked while a durable combat tick is pending.");
    }

    public long CurrentTick => _currentTick;

    public bool IsRegistered(EntityId combatantId) => _states.ContainsKey(combatantId);

    public CombatSpatialSimulationSnapshot CaptureState() => new(
        _currentTick,
        _states.Values.OrderBy(state => state.CombatantId.Value).Select(CaptureSpatialState).ToArray(),
        _previousStates.Values.OrderBy(state => state.CombatantId.Value).Select(CaptureSpatialState).ToArray());

    public static CombatSpatialSimulation RestoreState(CombatSpatialSimulationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.CurrentTick < 0)
            throw new InvalidDataException("The persisted spatial simulation tick is invalid.");
        var simulation = new CombatSpatialSimulation(snapshot.CurrentTick);
        foreach (var item in snapshot.CurrentStates)
        {
            var state = RestoreSpatialState(item);
            if (!simulation._states.TryAdd(state.CombatantId, state))
                throw new InvalidDataException("The persisted spatial state contains duplicate combatants.");
        }
        foreach (var item in snapshot.PreviousStates)
        {
            var state = RestoreSpatialState(item);
            if (!simulation._previousStates.TryAdd(state.CombatantId, state))
                throw new InvalidDataException("The persisted previous spatial state contains duplicate combatants.");
        }
        if (!simulation._states.Keys.ToHashSet().SetEquals(simulation._previousStates.Keys))
            throw new InvalidDataException("Current and previous spatial snapshots must contain the same combatants.");
        return simulation;
    }

    private static CombatSpatialEntitySnapshot CaptureSpatialState(CombatantSpatialState state) => new(
        state.CombatantId.Value, state.Position.X, state.Position.Y, state.Position.Z,
        state.Facing.ForwardX, state.Facing.ForwardZ,
        state.VelocityPerTick.X, state.VelocityPerTick.Y, state.VelocityPerTick.Z);

    private static CombatantSpatialState RestoreSpatialState(CombatSpatialEntitySnapshot state)
    {
        if (state.CombatantId == Guid.Empty)
            throw new InvalidDataException("The persisted spatial state contains an empty combatant ID.");
        return new CombatantSpatialState(new EntityId(state.CombatantId),
            new CombatVector3(state.X, state.Y, state.Z), new CombatFacing(state.FacingX, state.FacingZ),
            new CombatVector3(state.VelocityX, state.VelocityY, state.VelocityZ));
    }

    public void Register(CombatantSpatialState state)
    {
        EnsureExternalMutationAllowed();
        ArgumentNullException.ThrowIfNull(state);
        if (!_states.TryAdd(state.CombatantId, state))
            throw new InvalidOperationException($"Spatial state for '{state.CombatantId}' is already registered.");
        _previousStates.Add(state.CombatantId, state);
        StateChanged?.Invoke();
    }

    public void SetState(CombatantSpatialState state)
    {
        EnsureExternalMutationAllowed();
        ArgumentNullException.ThrowIfNull(state);
        if (!_states.ContainsKey(state.CombatantId))
            throw new KeyNotFoundException($"Spatial state for '{state.CombatantId}' is not registered.");
        _states[state.CombatantId] = state;
        _previousStates[state.CombatantId] = state;
        StateChanged?.Invoke();
    }

    /// <summary>
    /// Sets or replaces a combatant's continuous planar movement input.
    /// Direction is local to the combatant's facing; diagonal input is normalized
    /// so its total speed equals cardinal movement. Speed is supplied in world units per tick.
    /// A zero direction immediately stops continuous movement.
    /// </summary>
    public void SetContinuousMovementInput(
        EntityId combatantId,
        decimal localRight,
        decimal localForward,
        decimal speedPerTick)
    {
        EnsureExternalMutationAllowed();
        if (!_states.ContainsKey(combatantId))
            throw new KeyNotFoundException($"Spatial state for '{combatantId}' is not registered.");
        if (speedPerTick < 0m)
            throw new ArgumentOutOfRangeException(nameof(speedPerTick));

        if (localRight == 0m && localForward == 0m || speedPerTick == 0m)
        {
            _movementInputs.Remove(combatantId);
        }
        else
        {
            // Scale before squaring to avoid decimal overflow for large but valid input magnitudes.
            var scale = Math.Max(Math.Abs(localRight), Math.Abs(localForward));
            var scaledRight = localRight / scale;
            var scaledForward = localForward / scale;
            var length = DecimalSquareRoot((scaledRight * scaledRight) + (scaledForward * scaledForward));
            _movementInputs[combatantId] = new CombatContinuousMovementInput(
                scaledRight / length, scaledForward / length, speedPerTick);
        }
        StateChanged?.Invoke();
    }

    public void ClearContinuousMovementInput(EntityId combatantId)
    {
        EnsureExternalMutationAllowed();
        if (!_states.ContainsKey(combatantId))
            throw new KeyNotFoundException($"Spatial state for '{combatantId}' is not registered.");
        if (_movementInputs.Remove(combatantId))
            StateChanged?.Invoke();
    }

    private static decimal DecimalSquareRoot(decimal value)
    {
        if (value < 0m)
            throw new ArgumentOutOfRangeException(nameof(value));
        if (value == 0m)
            return 0m;

        var estimate = value >= 1m ? value : 1m;
        for (var iteration = 0; iteration < 32; iteration++)
        {
            var next = (estimate + (value / estimate)) / 2m;
            if (next == estimate)
                break;
            estimate = next;
        }
        return estimate;
    }

    public CombatantSpatialState GetState(EntityId combatantId) =>
        _states.TryGetValue(combatantId, out var state)
            ? state
            : throw new KeyNotFoundException($"Spatial state for '{combatantId}' is not registered.");

    public CombatantSpatialState GetPreviousState(EntityId combatantId) =>
        _previousStates.TryGetValue(combatantId, out var state)
            ? state
            : throw new KeyNotFoundException($"Previous spatial state for '{combatantId}' is not registered.");

    public IReadOnlyList<CombatantSpatialState> Snapshot() =>
        _states.Values.OrderBy(state => state.CombatantId.ToString(), StringComparer.Ordinal).ToArray();

    public void AdvanceOneTick(
        long tick,
        IReadOnlyList<CombatScheduledActionSnapshot> actionsAtPreviousTick)
    {
        EnsureExternalMutationAllowed();
        ArgumentNullException.ThrowIfNull(actionsAtPreviousTick);
        if (tick != _currentTick + 1)
            throw new ArgumentOutOfRangeException(nameof(tick), "Spatial simulation must advance exactly one tick at a time.");

        _previousStates.Clear();
        foreach (var pair in _states)
            _previousStates.Add(pair.Key, pair.Value);

        var displacementByCombatant = new Dictionary<EntityId, CombatVector3>();
        foreach (var action in actionsAtPreviousTick.OrderBy(action => action.ActionInstanceId))
        {
            var profile = action.Execution.Definition.RootMotion;
            if (profile is null)
                continue;

            if (!_states.TryGetValue(action.CombatantId, out var state))
                throw new InvalidOperationException($"Root motion owner '{action.CombatantId}' has no spatial state.");

            var elapsedTick = checked(action.Execution.ElapsedTicks + 1);
            if (elapsedTick > profile.DurationTicks)
                continue;

            if (displacementByCombatant.ContainsKey(action.CombatantId))
                throw new InvalidOperationException(
                    "Multiple simultaneous root-motion profiles for one combatant require an authored blending policy.");

            var local = profile.GetDisplacementForTick(elapsedTick);
            var world = new CombatVector3(
                (state.Facing.RightX * local.X) + (state.Facing.ForwardX * local.Z),
                local.Y,
                (state.Facing.RightZ * local.X) + (state.Facing.ForwardZ * local.Z));
            displacementByCombatant.Add(action.CombatantId, world);
        }

        foreach (var pair in _states.ToArray())
        {
            var displacement = displacementByCombatant.TryGetValue(pair.Key, out var rootMotion)
                ? rootMotion
                : GetContinuousDisplacement(pair.Value);
            _states[pair.Key] = pair.Value.WithMotion(
                pair.Value.Position + displacement,
                displacement);
        }

        _currentTick = tick;
        StateChanged?.Invoke();
    }

    private CombatVector3 GetContinuousDisplacement(CombatantSpatialState state)
    {
        if (!_movementInputs.TryGetValue(state.CombatantId, out var input))
            return CombatVector3.Zero;

        return new CombatVector3(
            ((state.Facing.RightX * input.LocalRight) + (state.Facing.ForwardX * input.LocalForward)) * input.SpeedPerTick,
            0m,
            ((state.Facing.RightZ * input.LocalRight) + (state.Facing.ForwardZ * input.LocalForward)) * input.SpeedPerTick);
    }

    private sealed record CombatContinuousMovementInput(
        decimal LocalRight, decimal LocalForward, decimal SpeedPerTick);
}
