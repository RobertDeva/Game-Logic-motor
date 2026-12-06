namespace MythicalExodus.Domain.Combat;

/// <summary>Kind of physical guard response. Elemental damage is resolved outside this model.</summary>
public enum ImpactGuardKind
{
    NormalBlock = 0,
    PlayerPerfectBlock = 1,
    EnemyPerfectBlock = 2
}

/// <summary>Reference scales and curve shape for the Impact Resonance model.</summary>
public sealed record ImpactResonanceParameters
{
    public ImpactResonanceParameters(
        decimal referencePhysicalDamage,
        decimal referenceRupture,
        decimal referenceStability,
        decimal referencePosturePressure,
        decimal ruptureExponent = 0.85m,
        decimal stabilityExponent = 1.35m,
        decimal debtSensitivity = 0.60m)
    {
        RequirePositive(referencePhysicalDamage, nameof(referencePhysicalDamage));
        RequirePositive(referenceRupture, nameof(referenceRupture));
        RequirePositive(referenceStability, nameof(referenceStability));
        RequirePositive(referencePosturePressure, nameof(referencePosturePressure));
        RequirePositive(ruptureExponent, nameof(ruptureExponent));
        RequirePositive(stabilityExponent, nameof(stabilityExponent));
        ArgumentOutOfRangeException.ThrowIfNegative(debtSensitivity);

        ReferencePhysicalDamage = referencePhysicalDamage;
        ReferenceRupture = referenceRupture;
        ReferenceStability = referenceStability;
        ReferencePosturePressure = referencePosturePressure;
        RuptureExponent = ruptureExponent;
        StabilityExponent = stabilityExponent;
        DebtSensitivity = debtSensitivity;
    }

    public decimal ReferencePhysicalDamage { get; }
    public decimal ReferenceRupture { get; }
    public decimal ReferenceStability { get; }
    public decimal ReferencePosturePressure { get; }
    public decimal RuptureExponent { get; }
    public decimal StabilityExponent { get; }
    public decimal DebtSensitivity { get; }

    private static void RequirePositive(decimal value, string name)
    {
        if (value <= 0m)
            throw new ArgumentOutOfRangeException(name, "The value must be greater than zero.");
    }
}

/// <summary>Structural state of one recipient at the instant a physical block is resolved.</summary>
public sealed record ImpactRecipientProfile
{
    public ImpactRecipientProfile(
        decimal derivedPostureStability,
        decimal equipmentAbsorptionLog = 0m,
        decimal guardAlignmentLog = 0m,
        decimal impactDebt = 0m,
        decimal debtCapacity = 1m,
        decimal debtDecayTimeSeconds = 1m)
    {
        if (derivedPostureStability <= 0m)
            throw new ArgumentOutOfRangeException(nameof(derivedPostureStability));
        if (impactDebt < 0m || impactDebt > 1m)
            throw new ArgumentOutOfRangeException(nameof(impactDebt), "Impact debt must be normalized between zero and one.");
        if (debtCapacity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(debtCapacity));
        if (debtDecayTimeSeconds <= 0m)
            throw new ArgumentOutOfRangeException(nameof(debtDecayTimeSeconds));

        DerivedPostureStability = derivedPostureStability;
        EquipmentAbsorptionLog = equipmentAbsorptionLog;
        GuardAlignmentLog = guardAlignmentLog;
        ImpactDebt = impactDebt;
        DebtCapacity = debtCapacity;
        DebtDecayTimeSeconds = debtDecayTimeSeconds;
    }

    public decimal DerivedPostureStability { get; }
    /// <summary>Log-space contribution; positive values improve absorption.</summary>
    public decimal EquipmentAbsorptionLog { get; }
    /// <summary>Log-space contribution; positive values represent better alignment.</summary>
    public decimal GuardAlignmentLog { get; }
    /// <summary>Internal normalized structural debt. It is not a player-facing resource.</summary>
    public decimal ImpactDebt { get; }
    /// <summary>Posture-pressure scale that determines how quickly debt accumulates.</summary>
    public decimal DebtCapacity { get; }
    public decimal DebtDecayTimeSeconds { get; }
}

/// <summary>Inputs for a physical impact that has been successfully blocked.</summary>
public sealed record ImpactResonanceInput
{
    public ImpactResonanceInput(
        decimal physicalDamageBeforeBlock,
        decimal attackerDerivedRupture,
        decimal attackSignatureLog,
        ImpactGuardKind guardKind,
        ImpactRecipientProfile defender,
        ImpactRecipientProfile? attacker = null)
    {
        if (physicalDamageBeforeBlock < 0m)
            throw new ArgumentOutOfRangeException(nameof(physicalDamageBeforeBlock));
        if (attackerDerivedRupture <= 0m)
            throw new ArgumentOutOfRangeException(nameof(attackerDerivedRupture));
        ArgumentNullException.ThrowIfNull(defender);
        if (guardKind == ImpactGuardKind.PlayerPerfectBlock && attacker is null)
            throw new ArgumentNullException(nameof(attacker), "A player perfect block requires the attacking enemy profile.");
        if (guardKind == ImpactGuardKind.EnemyPerfectBlock && attacker is null)
            throw new ArgumentNullException(nameof(attacker), "An enemy perfect block requires the attacking player profile.");
        if (!Enum.IsDefined(guardKind))
            throw new ArgumentOutOfRangeException(nameof(guardKind));

        PhysicalDamageBeforeBlock = physicalDamageBeforeBlock;
        AttackerDerivedRupture = attackerDerivedRupture;
        AttackSignatureLog = attackSignatureLog;
        GuardKind = guardKind;
        Defender = defender;
        Attacker = attacker;
    }

    public decimal PhysicalDamageBeforeBlock { get; }
    public decimal AttackerDerivedRupture { get; }
    /// <summary>Log-space attack signature: impact concentration, bluntness, penetration or torsion.</summary>
    public decimal AttackSignatureLog { get; }
    public ImpactGuardKind GuardKind { get; }
    public ImpactRecipientProfile Defender { get; }
    public ImpactRecipientProfile? Attacker { get; }
}

/// <summary>Resolved pressure and updated structural memory for both possible recipients.</summary>
public sealed record ImpactResonanceResult(
    decimal CollisionPressure,
    decimal DefenderAssignedPressure,
    decimal DefenderReceivedPressure,
    decimal AttackerAssignedPressure,
    decimal AttackerReceivedPressure,
    decimal DiscardedPressure,
    decimal DefenderNewImpactDebt,
    decimal? AttackerNewImpactDebt);

/// <summary>
/// Resolves blocked physical impacts using nonlinear collision resonance, recipient absorption,
/// perfect-block distribution and internal Impact Debt. It does not mutate combatant resources.
/// </summary>
public sealed class ImpactResonanceCalculator
{
    private const double LnTwo = 0.69314718055994530941723212145818d;
    private readonly ImpactResonanceParameters _parameters;

    public ImpactResonanceCalculator(ImpactResonanceParameters parameters) =>
        _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));

    public ImpactResonanceResult Calculate(ImpactResonanceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var collision = CalculateCollisionPressure(
            input.PhysicalDamageBeforeBlock,
            input.AttackerDerivedRupture,
            input.AttackSignatureLog);

        var defenderShare = input.GuardKind == ImpactGuardKind.NormalBlock ? 1m : 0.10m;
        var attackerShare = input.GuardKind == ImpactGuardKind.PlayerPerfectBlock ? 0.90m : 0m;

        var defenderAssigned = collision * defenderShare;
        var attackerAssigned = collision * attackerShare;
        var discarded = collision - defenderAssigned - attackerAssigned;

        var defenderReceived = ApplyStructuralResponse(defenderAssigned, input.Defender);
        var defenderDebt = AccumulateDebt(defenderReceived, input.Defender.DebtCapacity, input.Defender.ImpactDebt);

        decimal attackerReceived = 0m;
        decimal? attackerDebt = null;
        if (attackerAssigned > 0m && input.Attacker is not null)
        {
            attackerReceived = ApplyStructuralResponse(attackerAssigned, input.Attacker);
            attackerDebt = AccumulateDebt(attackerReceived, input.Attacker.DebtCapacity, input.Attacker.ImpactDebt);
        }

        return new ImpactResonanceResult(
            collision,
            defenderAssigned,
            defenderReceived,
            attackerAssigned,
            attackerReceived,
            discarded,
            defenderDebt,
            attackerDebt);
    }

    public decimal CalculateCollisionPressure(
        decimal physicalDamageBeforeBlock,
        decimal attackerDerivedRupture,
        decimal attackSignatureLog)
    {
        if (physicalDamageBeforeBlock < 0m)
            throw new ArgumentOutOfRangeException(nameof(physicalDamageBeforeBlock));
        if (attackerDerivedRupture <= 0m)
            throw new ArgumentOutOfRangeException(nameof(attackerDerivedRupture));
        if (physicalDamageBeforeBlock == 0m)
            return 0m;

        var damageRatio = (double)(physicalDamageBeforeBlock / _parameters.ReferencePhysicalDamage);
        var ruptureRatio = (double)(attackerDerivedRupture / _parameters.ReferenceRupture);
        var exponent = (double)_parameters.RuptureExponent;
        var signature = Math.Exp((double)attackSignatureLog);
        var inside = damageRatio * Math.Pow(ruptureRatio, exponent) * signature;
        var pressure = (double)_parameters.ReferencePosturePressure * Math.Log(1d + inside) / LnTwo;

        return ToFiniteDecimal(pressure, "Collision pressure exceeded the supported numeric range.");
    }

    public decimal ApplyStructuralResponse(decimal assignedPressure, ImpactRecipientProfile recipient)
    {
        if (assignedPressure < 0m)
            throw new ArgumentOutOfRangeException(nameof(assignedPressure));
        ArgumentNullException.ThrowIfNull(recipient);
        if (assignedPressure == 0m)
            return 0m;

        var effectiveStabilityLog =
            Math.Log((double)(recipient.DerivedPostureStability / _parameters.ReferenceStability)) +
            (double)recipient.EquipmentAbsorptionLog +
            (double)recipient.GuardAlignmentLog -
            (double)(_parameters.DebtSensitivity * recipient.ImpactDebt);

        var stabilityRatio = Math.Exp(effectiveStabilityLog);
        var response = 2d / (1d + Math.Pow(stabilityRatio, (double)_parameters.StabilityExponent));
        return ToFiniteDecimal((double)assignedPressure * response, "Received posture pressure exceeded the supported numeric range.");
    }

    public static decimal AccumulateDebt(decimal receivedPressure, decimal debtCapacity, decimal currentDebt)
    {
        if (receivedPressure < 0m)
            throw new ArgumentOutOfRangeException(nameof(receivedPressure));
        if (debtCapacity <= 0m)
            throw new ArgumentOutOfRangeException(nameof(debtCapacity));
        if (currentDebt < 0m || currentDebt > 1m)
            throw new ArgumentOutOfRangeException(nameof(currentDebt));
        if (receivedPressure == 0m)
            return currentDebt;

        var next = 1d - (1d - (double)currentDebt) *
            Math.Exp(-(double)(receivedPressure / debtCapacity));
        return (decimal)Math.Clamp(next, 0d, 1d);
    }

    public static decimal DecayDebt(decimal currentDebt, decimal elapsedSeconds, decimal decayTimeSeconds)
    {
        if (currentDebt < 0m || currentDebt > 1m)
            throw new ArgumentOutOfRangeException(nameof(currentDebt));
        if (elapsedSeconds < 0m)
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        if (decayTimeSeconds <= 0m)
            throw new ArgumentOutOfRangeException(nameof(decayTimeSeconds));
        if (elapsedSeconds == 0m || currentDebt == 0m)
            return currentDebt;

        var next = (double)currentDebt * Math.Exp(-(double)(elapsedSeconds / decayTimeSeconds));
        return (decimal)Math.Clamp(next, 0d, 1d);
    }

    private static decimal ToFiniteDecimal(double value, string message)
    {
        if (!double.IsFinite(value) || value < 0d || value > (double)decimal.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(value), message);
        return (decimal)value;
    }
}
