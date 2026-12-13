namespace MythicalExodus.Domain.Combat.WeaponArts;

/// <summary>Stable identity of an authored weapon-art discipline.</summary>
public readonly record struct WeaponArtId
{
    public WeaponArtId(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        Value = value.Trim();
    }

    public string Value { get; }
    public bool IsValid => !string.IsNullOrWhiteSpace(Value);
    public override string ToString() => Value;
}

/// <summary>Normalized active interval within one movement's logical duration.</summary>
public sealed record ActiveWindow
{
    public ActiveWindow(decimal start, decimal end)
    {
        if (start < 0m || end > 1m || start >= end)
            throw new ArgumentOutOfRangeException(nameof(start), "An active window must satisfy 0 <= start < end <= 1.");
        Start = start;
        End = end;
    }

    public decimal Start { get; }
    public decimal End { get; }
}

/// <summary>
/// Immutable, engine-agnostic authored movement data. This is content, not a
/// runtime action scheduler and not a collision implementation.
/// </summary>
public sealed record WeaponArtMovement
{
    public WeaponArtMovement(
        string id,
        string name,
        string category,
        string provenance,
        IReadOnlyList<string> startStates,
        int durationMilliseconds,
        decimal rootMotionX,
        decimal rootMotionZ,
        IReadOnlyList<ActiveWindow> activeWindows,
        IReadOnlyList<string> targetSectors,
        decimal vitalityDamage,
        decimal posturePressure,
        int recoveryMilliseconds,
        string collisionProfile,
        string notes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        ArgumentException.ThrowIfNullOrWhiteSpace(provenance);
        ArgumentException.ThrowIfNullOrWhiteSpace(collisionProfile);
        ArgumentNullException.ThrowIfNull(startStates);
        ArgumentNullException.ThrowIfNull(activeWindows);
        ArgumentNullException.ThrowIfNull(targetSectors);
        ArgumentNullException.ThrowIfNull(notes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationMilliseconds);
        ArgumentOutOfRangeException.ThrowIfNegative(recoveryMilliseconds);
        ArgumentOutOfRangeException.ThrowIfNegative(vitalityDamage);
        ArgumentOutOfRangeException.ThrowIfNegative(posturePressure);

        if (startStates.Count == 0)
            throw new ArgumentException("At least one valid start state is required.", nameof(startStates));
        if (activeWindows.Count == 0)
            throw new ArgumentException("At least one active window is required.", nameof(activeWindows));
        if (targetSectors.Count == 0)
            throw new ArgumentException("At least one target sector is required.", nameof(targetSectors));

        var orderedWindows = activeWindows.OrderBy(window => window.Start).ToArray();
        for (var index = 1; index < orderedWindows.Length; index++)
        {
            if (orderedWindows[index - 1].End > orderedWindows[index].Start)
                throw new ArgumentException("Active windows cannot overlap.", nameof(activeWindows));
        }

        Id = id.Trim();
        Name = name.Trim();
        Category = category.Trim();
        Provenance = provenance.Trim();
        StartStates = Array.AsReadOnly(startStates.Select(value => Required(value, nameof(startStates))).ToArray());
        DurationMilliseconds = durationMilliseconds;
        DurationTicks = Math.Max(1, (int)Math.Round(durationMilliseconds * 60m / 1000m, MidpointRounding.AwayFromZero));
        RootMotionX = rootMotionX;
        RootMotionZ = rootMotionZ;
        ActiveWindows = Array.AsReadOnly(orderedWindows);
        TargetSectors = Array.AsReadOnly(targetSectors.Select(value => Required(value, nameof(targetSectors))).ToArray());
        VitalityDamage = vitalityDamage;
        PosturePressure = posturePressure;
        RecoveryMilliseconds = recoveryMilliseconds;
        RecoveryTicks = (int)Math.Round(recoveryMilliseconds * 60m / 1000m, MidpointRounding.AwayFromZero);
        CollisionProfile = collisionProfile.Trim();
        Notes = notes.Trim();
    }

    public string Id { get; }
    public string Name { get; }
    public string Category { get; }
    public string Provenance { get; }
    public IReadOnlyList<string> StartStates { get; }
    public int DurationMilliseconds { get; }
    public int DurationTicks { get; }
    public decimal RootMotionX { get; }
    public decimal RootMotionZ { get; }
    public IReadOnlyList<ActiveWindow> ActiveWindows { get; }
    public IReadOnlyList<string> TargetSectors { get; }
    public decimal VitalityDamage { get; }
    public decimal PosturePressure { get; }
    public int RecoveryMilliseconds { get; }
    public int RecoveryTicks { get; }
    public string CollisionProfile { get; }
    public string Notes { get; }

    private static string Required(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value.Trim();
    }
}

/// <summary>
/// Physical reference dimensions authored for a weapon. Units are explicit;
/// this definition does not imply a pose or motion trajectory.
/// </summary>
public sealed record WeaponGeometryDefinition
{
    public WeaponGeometryDefinition(
        string units,
        decimal totalLength,
        decimal bladeLength,
        decimal gripLength,
        decimal guardWidth,
        decimal bladeSweepRadius,
        decimal pointRadius,
        decimal guardRadius,
        decimal pommelRadius,
        int substepsPerTick,
        decimal substepThresholdMeters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(units);
        if (!string.Equals(units, "metres", StringComparison.Ordinal))
            throw new ArgumentException("Weapon geometry must be expressed in metres.", nameof(units));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(totalLength);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bladeLength);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(gripLength);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(guardWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bladeSweepRadius);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pointRadius);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(guardRadius);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pommelRadius);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(substepsPerTick);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(substepThresholdMeters);

        Units = units;
        TotalLength = totalLength;
        BladeLength = bladeLength;
        GripLength = gripLength;
        GuardWidth = guardWidth;
        BladeSweepRadius = bladeSweepRadius;
        PointRadius = pointRadius;
        GuardRadius = guardRadius;
        PommelRadius = pommelRadius;
        SubstepsPerTick = substepsPerTick;
        SubstepThresholdMeters = substepThresholdMeters;
    }

    public string Units { get; }
    public decimal TotalLength { get; }
    public decimal BladeLength { get; }
    public decimal GripLength { get; }
    public decimal GuardWidth { get; }
    public decimal BladeSweepRadius { get; }
    public decimal PointRadius { get; }
    public decimal GuardRadius { get; }
    public decimal PommelRadius { get; }
    public int SubstepsPerTick { get; }
    public decimal SubstepThresholdMeters { get; }
}

/// <summary>Immutable weapon-art definition loaded from authored content.</summary>
public sealed class WeaponArtDefinition
{
    private readonly Dictionary<string, WeaponArtMovement> _movements;

    public WeaponArtDefinition(
        WeaponArtId id,
        int version,
        string weapon,
        string classIdentity,
        int simulationFrequencyHz,
        IReadOnlyList<string> guards,
        IReadOnlyList<WeaponArtMovement> movements,
        IReadOnlyList<string> transitionRules,
        WeaponGeometryDefinition? geometry = null)
    {
        if (!id.IsValid) throw new ArgumentException("A valid weapon-art ID is required.", nameof(id));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        ArgumentException.ThrowIfNullOrWhiteSpace(weapon);
        ArgumentException.ThrowIfNullOrWhiteSpace(classIdentity);
        if (simulationFrequencyHz != 60)
            throw new ArgumentOutOfRangeException(nameof(simulationFrequencyHz), "This baseline is authored for 60 Hz logical simulation.");
        ArgumentNullException.ThrowIfNull(guards);
        ArgumentNullException.ThrowIfNull(movements);
        ArgumentNullException.ThrowIfNull(transitionRules);
        if (guards.Count != 6)
            throw new ArgumentException("The longsword baseline must define exactly six guards.", nameof(guards));
        if (movements.Count != 32)
            throw new ArgumentException("The longsword v3.0 baseline must define exactly 32 quantified movements.", nameof(movements));

        Id = id;
        Version = version;
        Weapon = weapon.Trim();
        ClassIdentity = classIdentity.Trim();
        SimulationFrequencyHz = simulationFrequencyHz;
        Guards = Array.AsReadOnly(guards.Select(value => Required(value, nameof(guards))).ToArray());
        var movementArray = movements.ToArray();
        _movements = new Dictionary<string, WeaponArtMovement>(StringComparer.Ordinal);
        foreach (var movement in movementArray)
        {
            if (!_movements.TryAdd(movement.Id, movement))
                throw new ArgumentException($"Duplicate movement ID '{movement.Id}'.", nameof(movements));
        }
        Movements = Array.AsReadOnly(movementArray);
        TransitionRules = Array.AsReadOnly(transitionRules.Select(value => Required(value, nameof(transitionRules))).ToArray());
        Geometry = geometry;
    }

    public WeaponArtId Id { get; }
    public int Version { get; }
    public string Weapon { get; }
    public string ClassIdentity { get; }
    public int SimulationFrequencyHz { get; }
    public IReadOnlyList<string> Guards { get; }
    public IReadOnlyList<WeaponArtMovement> Movements { get; }
    public IReadOnlyList<string> TransitionRules { get; }
    public WeaponGeometryDefinition? Geometry { get; }

    public WeaponArtMovement? FindMovement(string id) =>
        !string.IsNullOrWhiteSpace(id) && _movements.TryGetValue(id, out var movement) ? movement : null;

    public WeaponArtMovement GetRequiredMovement(string id) =>
        FindMovement(id) ?? throw new KeyNotFoundException($"Weapon-art movement '{id}' was not found.");

    private static string Required(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value.Trim();
    }
}
