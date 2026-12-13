using MythicalExodus.Domain.Combat;
using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Application.Combat;

/// <summary>
/// Applies authored root motion to authoritative combatant positions on each logical tick.
/// Retains the immediately preceding snapshot for deterministic swept-contact queries.
/// It does not perform collision resolution or navigation.
/// </summary>
public sealed class CombatSpatialSimulation
{
    private readonly Dictionary<EntityId, CombatantSpatialState> _states = [];
    private readonly Dictionary<EntityId, CombatantSpatialState> _previousStates = [];
    private long _currentTick;

    public CombatSpatialSimulation(long initialTick = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialTick);
        _currentTick = initialTick;
    }

    public long CurrentTick => _currentTick;

    public void Register(CombatantSpatialState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!_states.TryAdd(state.CombatantId, state))
            throw new InvalidOperationException($"Spatial state for '{state.CombatantId}' is already registered.");
        _previousStates.Add(state.CombatantId, state);
    }

    public void SetState(CombatantSpatialState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!_states.ContainsKey(state.CombatantId))
            throw new KeyNotFoundException($"Spatial state for '{state.CombatantId}' is not registered.");
        _states[state.CombatantId] = state;
        // Explicit external repositioning is a discontinuity, not a swept movement path.
        _previousStates[state.CombatantId] = state;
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
            var displacement = displacementByCombatant.TryGetValue(pair.Key, out var value)
                ? value
                : CombatVector3.Zero;
            _states[pair.Key] = pair.Value.WithMotion(
                pair.Value.Position + displacement,
                displacement);
        }

        _currentTick = tick;
    }
}
