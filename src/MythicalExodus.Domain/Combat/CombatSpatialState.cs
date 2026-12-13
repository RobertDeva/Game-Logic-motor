namespace MythicalExodus.Domain.Combat;

/// <summary>Deterministic decimal vector in world units; Y is vertical.</summary>
public readonly record struct CombatVector3(decimal X, decimal Y, decimal Z)
{
    public static CombatVector3 Zero => new(0m, 0m, 0m);
    public static CombatVector3 operator +(CombatVector3 left, CombatVector3 right) =>
        new(left.X + right.X, left.Y + right.Y, left.Z + right.Z);
    public static CombatVector3 operator -(CombatVector3 left, CombatVector3 right) =>
        new(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
    public static CombatVector3 operator *(CombatVector3 value, decimal scale) =>
        new(value.X * scale, value.Y * scale, value.Z * scale);
}

/// <summary>
/// Quantized planar facing represented as a unit vector instead of an angle.
/// This avoids platform-dependent trigonometric calculations in authoritative movement.
/// </summary>
public sealed record CombatFacing
{
    private const decimal UnitTolerance = 0.0001m;

    public CombatFacing(decimal forwardX, decimal forwardZ)
    {
        var lengthSquared = (forwardX * forwardX) + (forwardZ * forwardZ);
        if (Math.Abs(lengthSquared - 1m) > UnitTolerance)
            throw new ArgumentException("Facing must be a normalized planar direction.");

        ForwardX = forwardX;
        ForwardZ = forwardZ;
    }

    public decimal ForwardX { get; }
    public decimal ForwardZ { get; }
    public decimal RightX => ForwardZ;
    public decimal RightZ => -ForwardX;

    public static CombatFacing Forward => new(0m, 1m);
}

/// <summary>Authoritative spatial snapshot for one combatant.</summary>
public sealed record CombatantSpatialState
{
    public CombatantSpatialState(
        MythicalExodus.Domain.Primitives.EntityId combatantId,
        CombatVector3 position,
        CombatFacing facing,
        CombatVector3 velocityPerTick)
    {
        if (combatantId.IsEmpty)
            throw new ArgumentException("A valid combatant identifier is required.", nameof(combatantId));
        ArgumentNullException.ThrowIfNull(facing);

        CombatantId = combatantId;
        Position = position;
        Facing = facing;
        VelocityPerTick = velocityPerTick;
    }

    public MythicalExodus.Domain.Primitives.EntityId CombatantId { get; }
    public CombatVector3 Position { get; }
    public CombatFacing Facing { get; }
    public CombatVector3 VelocityPerTick { get; }

    public CombatantSpatialState WithMotion(CombatVector3 position, CombatVector3 velocityPerTick) =>
        new(CombatantId, position, Facing, velocityPerTick);

    public CombatantSpatialState WithFacing(CombatFacing facing) =>
        new(CombatantId, Position, facing, VelocityPerTick);
}

/// <summary>A cumulative local-space root-motion sample at an elapsed action tick.</summary>
public sealed record CombatRootMotionKeyframe
{
    public CombatRootMotionKeyframe(int tick, CombatVector3 cumulativeDisplacement)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        Tick = tick;
        CumulativeDisplacement = cumulativeDisplacement;
    }

    public int Tick { get; }
    public CombatVector3 CumulativeDisplacement { get; }
}

/// <summary>
/// Immutable authored root-motion curve. Samples are cumulative local displacement,
/// interpolated linearly with decimal arithmetic; no animation data is authoritative.
/// </summary>
public sealed class CombatRootMotionProfile
{
    private readonly CombatRootMotionKeyframe[] _keyframes;

    public CombatRootMotionProfile(IEnumerable<CombatRootMotionKeyframe> keyframes)
    {
        ArgumentNullException.ThrowIfNull(keyframes);
        _keyframes = keyframes.ToArray();
        if (_keyframes.Any(keyframe => keyframe is null))
            throw new ArgumentException("Root-motion keyframes cannot contain null entries.", nameof(keyframes));
        if (_keyframes.Length < 2)
            throw new ArgumentException("Root motion requires at least a start and an end keyframe.", nameof(keyframes));
        if (_keyframes[0].Tick != 0 || _keyframes[0].CumulativeDisplacement != CombatVector3.Zero)
            throw new ArgumentException("Root motion must start at tick zero with zero displacement.", nameof(keyframes));

        for (var index = 1; index < _keyframes.Length; index++)
        {
            if (_keyframes[index].Tick <= _keyframes[index - 1].Tick)
                throw new ArgumentException("Root-motion keyframe ticks must be strictly increasing.", nameof(keyframes));
        }

        Keyframes = Array.AsReadOnly(_keyframes);
    }

    public IReadOnlyList<CombatRootMotionKeyframe> Keyframes { get; }
    public int DurationTicks => _keyframes[^1].Tick;

    public CombatVector3 GetCumulativeDisplacement(int elapsedTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedTick);
        if (elapsedTick >= DurationTicks)
            return _keyframes[^1].CumulativeDisplacement;

        for (var index = 1; index < _keyframes.Length; index++)
        {
            var next = _keyframes[index];
            if (elapsedTick > next.Tick)
                continue;

            var previous = _keyframes[index - 1];
            var fraction = (decimal)(elapsedTick - previous.Tick) / (next.Tick - previous.Tick);
            return previous.CumulativeDisplacement +
                   ((next.CumulativeDisplacement - previous.CumulativeDisplacement) * fraction);
        }

        return _keyframes[^1].CumulativeDisplacement;
    }

    public CombatVector3 GetDisplacementForTick(int elapsedTick)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(elapsedTick);
        return GetCumulativeDisplacement(elapsedTick) -
               GetCumulativeDisplacement(elapsedTick - 1);
    }
}
