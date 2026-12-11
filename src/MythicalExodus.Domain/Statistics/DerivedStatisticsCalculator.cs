namespace MythicalExodus.Domain.Statistics;

using MythicalExodus.Domain.Characters;

/// <summary>Stable identifiers for player statistics derived from the eight primary attributes.</summary>
public enum DerivedStatisticId
{
    MaximumVitality,
    MaximumAura,
    MaximumMana,
    MaximumPrana,
    MaximumNaturalEnergy,
    MaximumAstralPower,
    MaximumAbyssalEnergy,
    PhysicalDefense,
    FireDefense,
    IceDefense,
    ElectricityDefense,
    LightDefense,
    DarknessDefense,
    PhysicalAbsorption,
    FireAbsorption,
    IceAbsorption,
    ElectricityAbsorption,
    LightAbsorption,
    DarknessAbsorption,
    MaximumPosture,
    PostureRecoveryRate,
    PostureStability,
    PostureBreakResistance,
    PostureBreakPowerRating,
    PoisonResistance,
    BleedResistance,
    FreezeResistance,
    PoisonBuildUp,
    BleedBuildUp,
    FreezeBuildUp,
    MovementSpeed,
    RunningSpeed,
    DodgeSpeed,
    DodgeDistance,
    JumpSpeed,
    JumpHeight,
    AttackSpeedMultiplier,
    ArtCastSpeedMultiplier,
    ActionRecoverySpeedMultiplier,
    CriticalDamageMultiplier,
    CounterAttackMultiplier,
    AttackPrecisionMultiplier,
    MaximumCarryCapacity,
    WeaponCarryCapacity,
    ArmorCarryCapacity,
    AccessoryCarryCapacity,
    ArtPowerMultiplier,
    ArtEnergyCostMultiplier,
    SpecialEffectPowerMultiplier,
    AppliedEffectDurationMultiplier,
    NegativeStatusDurationMultiplier,
    ItemDiscoveryMultiplier,
    MaterialDropChanceMultiplier,
    GatheringEfficiencyMultiplier
}

/// <summary>Unit attached to a derived statistic so consumers cannot confuse rates, distances and multipliers.</summary>
public enum DerivedStatisticUnit
{
    VitalityPoints,
    EnergyUnits,
    DefensePoints,
    AbsorptionPercent,
    ResistanceFraction,
    PosturePoints,
    PercentPerSecond,
    StructuralIndex,
    RatingPoints,
    ResistanceRating,
    BuildUpRating,
    MetersPerSecond,
    Meters,
    Multiplier,
    CapacityUnits
}

/// <summary>Semantic role retained from the approved attribute matrix.</summary>
public enum AttributeInfluenceRole
{
    Principal,
    Secondary
}

/// <summary>Auditable contribution of one primary attribute to one derived statistic.</summary>
public sealed record DerivedAttributeContribution(
    CharacterAttribute Attribute,
    AttributeInfluenceRole Role,
    decimal MaximumBudget,
    decimal NormalizedAttributeValue,
    decimal AppliedContribution);

/// <summary>One derived value together with its unit and complete contribution trace.</summary>
public sealed class DerivedStatisticValue
{
    private readonly DerivedAttributeContribution[] _contributions;
    private readonly IReadOnlyList<DerivedAttributeContribution> _readOnlyContributions;

    public DerivedStatisticValue(
        DerivedStatisticId id,
        DerivedStatisticUnit unit,
        decimal baseValue,
        decimal value,
        IEnumerable<DerivedAttributeContribution>? contributions = null)
    {
        Id = id;
        Unit = unit;
        BaseValue = baseValue;
        Value = value;
        _contributions = contributions?.ToArray() ?? [];
        _readOnlyContributions = Array.AsReadOnly(_contributions);
    }

    public DerivedStatisticId Id { get; }
    public DerivedStatisticUnit Unit { get; }
    public decimal BaseValue { get; }
    public decimal Value { get; }
    public IReadOnlyList<DerivedAttributeContribution> Contributions => _readOnlyContributions;
}

/// <summary>Immutable, complete snapshot of the derived-statistics policy for one attribute set.</summary>
public sealed class DerivedStatisticsSnapshot
{
    private readonly IReadOnlyDictionary<DerivedStatisticId, DerivedStatisticValue> _values;

    public DerivedStatisticsSnapshot(IEnumerable<DerivedStatisticValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var dictionary = values.ToDictionary(value => value.Id);
        if (dictionary.Count != Enum.GetValues<DerivedStatisticId>().Length)
            throw new ArgumentException("A complete derived-statistics snapshot must contain every defined statistic.", nameof(values));

        _values = new System.Collections.ObjectModel.ReadOnlyDictionary<DerivedStatisticId, DerivedStatisticValue>(dictionary);
    }

    public IReadOnlyDictionary<DerivedStatisticId, DerivedStatisticValue> Values => _values;

    public DerivedStatisticValue this[DerivedStatisticId id] =>
        _values.TryGetValue(id, out var value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown derived statistic.");

    public decimal Get(DerivedStatisticId id) => this[id].Value;
}

/// <summary>
/// Five-segment normalized curve for derived statistics. This is deliberately separate
/// from AttributeScalingCurveSet.Version1, which remains the existing offensive curve.
/// Domain is 0..99; the player CharacterAttributes contract itself remains 1..99.
/// </summary>
public sealed record DerivedAttributeScalingCurve
{
    public const decimal NormalizationDenominator = 45.4m;

    public decimal Evaluate(int attributeValue)
    {
        if (attributeValue is < 0 or > 99)
            throw new ArgumentOutOfRangeException(nameof(attributeValue));

        var first = Math.Clamp(attributeValue, 0, 10);
        var second = Math.Clamp(attributeValue - 10, 0, 20);
        var third = Math.Clamp(attributeValue - 30, 0, 30);
        var fourth = Math.Clamp(attributeValue - 60, 0, 20);
        var fifth = Math.Clamp(attributeValue - 80, 0, 19);

        return (
            first +
            (0.75m * second) +
            (0.45m * third) +
            (0.25m * fourth) +
            (0.10m * fifth)) / NormalizationDenominator;
    }
}

/// <summary>Versioned curve policy for derived statistics; never reused by offensive v1.0.</summary>
public static class DerivedAttributeScalingCurveSet
{
    public const string Version = "DerivedStatsCurve.V1";
    public static DerivedAttributeScalingCurve Version1 { get; } = new();
}

/// <summary>
/// Pure central calculator for the v1.0 player derived-statistics baseline.
/// It consumes only the approved eight primary attributes and does not apply equipment,
/// temporary effects, enemy scaling, damage resolution or resource regeneration.
/// </summary>
public sealed class DerivedStatisticsCalculator
{
    private const decimal GravityMetersPerSecondSquared = 9.81m;

    private readonly DerivedAttributeScalingCurve _curve;

    public DerivedStatisticsCalculator(DerivedAttributeScalingCurve? curve = null)
    {
        _curve = curve ?? DerivedAttributeScalingCurveSet.Version1;
    }

    public DerivedStatisticsSnapshot Calculate(CharacterAttributes attributes)
    {
        var selected = Enum.GetValues<DerivedStatisticId>().ToHashSet();
        return new DerivedStatisticsSnapshot(CalculateValues(attributes, selected));
    }

    /// <summary>
    /// Calculates only the requested outputs and the prerequisite outputs required by
    /// their formulas. Unrequested independent formulas are not evaluated.
    /// </summary>
    public IReadOnlyDictionary<DerivedStatisticId, DerivedStatisticValue> CalculateSelected(
        CharacterAttributes attributes,
        IEnumerable<DerivedStatisticId> requestedStatistics)
    {
        ArgumentNullException.ThrowIfNull(requestedStatistics);
        var requested = requestedStatistics.ToHashSet();
        foreach (var statistic in requested)
        {
            if (!Enum.IsDefined(statistic))
                throw new ArgumentOutOfRangeException(nameof(requestedStatistics), statistic, "Unknown derived statistic.");
        }

        var required = new HashSet<DerivedStatisticId>(requested);
        var pending = new Queue<DerivedStatisticId>(requested);
        while (pending.TryDequeue(out var statistic))
        {
            foreach (var prerequisite in DerivedStatisticsDependencyGraph.CalculationPrerequisites(statistic))
            {
                if (required.Add(prerequisite))
                    pending.Enqueue(prerequisite);
            }
        }

        var selectedValues = CalculateValues(attributes, required)
            .Where(value => requested.Contains(value.Id))
            .ToDictionary(value => value.Id);
        return new System.Collections.ObjectModel.ReadOnlyDictionary<DerivedStatisticId, DerivedStatisticValue>(selectedValues);
    }

    private List<DerivedStatisticValue> CalculateValues(
        CharacterAttributes attributes,
        HashSet<DerivedStatisticId> selected)
    {
        ArgumentNullException.ThrowIfNull(attributes);

        var normalized = Enum.GetValues<CharacterAttribute>()
            .ToDictionary(attribute => attribute, attribute => _curve.Evaluate(attributes[attribute]));
        var values = new List<DerivedStatisticValue>(selected.Count);

        void Add(
            DerivedStatisticId id,
            DerivedStatisticUnit unit,
            decimal baseValue,
            params (CharacterAttribute Attribute, AttributeInfluenceRole Role, decimal Budget)[] inputs)
        {
            if (!selected.Contains(id))
                return;

            var contributions = inputs.Select(input => new DerivedAttributeContribution(
                input.Attribute,
                input.Role,
                input.Budget,
                normalized[input.Attribute],
                input.Budget * normalized[input.Attribute])).ToArray();

            values.Add(new DerivedStatisticValue(
                id,
                unit,
                baseValue,
                baseValue + contributions.Sum(item => item.AppliedContribution),
                contributions));
        }

        void AddFixed(DerivedStatisticId id, DerivedStatisticUnit unit, decimal value)
        {
            if (selected.Contains(id))
                values.Add(new DerivedStatisticValue(id, unit, value, value));
        }

        void AddEqualWeighted(DerivedStatisticId id, DerivedStatisticUnit unit, decimal baseValue,
            decimal totalBudget, AttributeInfluenceRole role, params CharacterAttribute[] attributes)
        {
            if (!selected.Contains(id))
                return;

            var share = totalBudget / attributes.Length;
            var finalBudget = totalBudget - (share * (attributes.Length - 1));
            var targetContribution = totalBudget * (attributes.Sum(attribute => F(attribute)) / attributes.Length);
            var appliedTotal = 0m;
            var contributions = new List<DerivedAttributeContribution>(attributes.Length);
            for (var index = 0; index < attributes.Length; index++)
            {
                var attribute = attributes[index];
                var budget = index == attributes.Length - 1 ? finalBudget : share;
                var applied = index == attributes.Length - 1
                    ? targetContribution - appliedTotal
                    : budget * F(attribute);
                contributions.Add(new DerivedAttributeContribution(attribute, role, budget, F(attribute), applied));
                appliedTotal += applied;
            }
            values.Add(new DerivedStatisticValue(id, unit, baseValue, baseValue + targetContribution, contributions));
        }

        void AddReduction(DerivedStatisticId id, DerivedStatisticUnit unit, decimal baseValue,
            CharacterAttribute attribute, AttributeInfluenceRole role, decimal maximumReduction)
        {
            if (!selected.Contains(id))
                return;

            var normalizedValue = normalized[attribute];
            var appliedReduction = maximumReduction * normalizedValue;
            var contribution = new DerivedAttributeContribution(
                attribute, role, maximumReduction, normalizedValue, -appliedReduction);
            values.Add(new DerivedStatisticValue(id, unit, baseValue, baseValue - appliedReduction, [contribution]));
        }

        decimal F(CharacterAttribute attribute) => normalized[attribute];

        if (selected.Contains(DerivedStatisticId.MaximumVitality))
        {
        // Vitality: one dominant contribution and seven bounded secondary contributions.
        var secondaryVitalityAttributes = new[]
        {
            CharacterAttribute.Strength, CharacterAttribute.Agility, CharacterAttribute.Endurance,
            CharacterAttribute.Willpower, CharacterAttribute.Rupture, CharacterAttribute.Dexterity,
            CharacterAttribute.Harmony
        };
        var secondaryVitalityShare = 900m / 7m;
        var finalSecondaryVitalityShare = 900m - (secondaryVitalityShare * 6m);
        var secondaryVitalityTotal = 900m * (secondaryVitalityAttributes.Sum(attribute => F(attribute)) / 7m);
        var vitalityContributions = new List<DerivedAttributeContribution>
        {
            new(CharacterAttribute.Vitality, AttributeInfluenceRole.Principal, 3600m,
                F(CharacterAttribute.Vitality), 3600m * F(CharacterAttribute.Vitality))
        };
        var appliedSecondaryTotal = 0m;
        for (var index = 0; index < secondaryVitalityAttributes.Length; index++)
        {
            var attribute = secondaryVitalityAttributes[index];
            var budget = index == secondaryVitalityAttributes.Length - 1
                ? finalSecondaryVitalityShare
                : secondaryVitalityShare;
            var applied = index == secondaryVitalityAttributes.Length - 1
                ? secondaryVitalityTotal - appliedSecondaryTotal
                : budget * F(attribute);
            vitalityContributions.Add(new DerivedAttributeContribution(
                attribute, AttributeInfluenceRole.Secondary, budget, F(attribute), applied));
            appliedSecondaryTotal += applied;
        }
        values.Add(new DerivedStatisticValue(
            DerivedStatisticId.MaximumVitality,
            DerivedStatisticUnit.VitalityPoints,
            500m,
            500m + (3600m * F(CharacterAttribute.Vitality)) + secondaryVitalityTotal,
            vitalityContributions));

        }

        Add(DerivedStatisticId.MaximumAura, DerivedStatisticUnit.EnergyUnits, 0m,
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Principal, 1000m),
            (CharacterAttribute.Strength, AttributeInfluenceRole.Secondary, 250m));
        Add(DerivedStatisticId.MaximumMana, DerivedStatisticUnit.EnergyUnits, 0m,
            (CharacterAttribute.Harmony, AttributeInfluenceRole.Principal, 1000m),
            (CharacterAttribute.Willpower, AttributeInfluenceRole.Secondary, 250m));
        Add(DerivedStatisticId.MaximumPrana, DerivedStatisticUnit.EnergyUnits, 0m,
            (CharacterAttribute.Agility, AttributeInfluenceRole.Principal, 1000m),
            (CharacterAttribute.Dexterity, AttributeInfluenceRole.Secondary, 250m));

        if (selected.Contains(DerivedStatisticId.MaximumNaturalEnergy))
            AddFixed(DerivedStatisticId.MaximumNaturalEnergy, DerivedStatisticUnit.EnergyUnits,
                (values.Single(value => value.Id == DerivedStatisticId.MaximumAura).Value +
                 values.Single(value => value.Id == DerivedStatisticId.MaximumMana).Value) / 4m);
        if (selected.Contains(DerivedStatisticId.MaximumAstralPower))
            AddFixed(DerivedStatisticId.MaximumAstralPower, DerivedStatisticUnit.EnergyUnits,
                (values.Single(value => value.Id == DerivedStatisticId.MaximumMana).Value +
                 values.Single(value => value.Id == DerivedStatisticId.MaximumPrana).Value) / 4m);
        if (selected.Contains(DerivedStatisticId.MaximumAbyssalEnergy))
            AddFixed(DerivedStatisticId.MaximumAbyssalEnergy, DerivedStatisticUnit.EnergyUnits,
                (values.Single(value => value.Id == DerivedStatisticId.MaximumPrana).Value +
                 values.Single(value => value.Id == DerivedStatisticId.MaximumAura).Value) / 4m);

        // Flat defenses and absorptions remain separate outputs for the defensive pipeline.
        Add(DerivedStatisticId.PhysicalDefense, DerivedStatisticUnit.DefensePoints, 0m,
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Principal, 100m),
            (CharacterAttribute.Strength, AttributeInfluenceRole.Secondary, 25m),
            (CharacterAttribute.Endurance, AttributeInfluenceRole.Secondary, 25m));

        foreach (var elementalDefense in new[]
        {
            DerivedStatisticId.FireDefense, DerivedStatisticId.IceDefense,
            DerivedStatisticId.ElectricityDefense, DerivedStatisticId.LightDefense,
            DerivedStatisticId.DarknessDefense
        })
        {
            Add(elementalDefense, DerivedStatisticUnit.DefensePoints, 0m,
                (CharacterAttribute.Vitality, AttributeInfluenceRole.Secondary, 20m),
                (CharacterAttribute.Endurance, AttributeInfluenceRole.Secondary, 20m),
                (CharacterAttribute.Harmony, AttributeInfluenceRole.Secondary, 20m));
        }

        Add(DerivedStatisticId.PhysicalAbsorption, DerivedStatisticUnit.AbsorptionPercent, 0m,
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Principal, 15m),
            (CharacterAttribute.Endurance, AttributeInfluenceRole.Principal, 15m));

        foreach (var elementalAbsorption in new[]
        {
            DerivedStatisticId.FireAbsorption, DerivedStatisticId.IceAbsorption,
            DerivedStatisticId.ElectricityAbsorption, DerivedStatisticId.LightAbsorption,
            DerivedStatisticId.DarknessAbsorption
        })
        {
            Add(elementalAbsorption, DerivedStatisticUnit.AbsorptionPercent, 0m,
                (CharacterAttribute.Endurance, AttributeInfluenceRole.Principal, 12.5m),
                (CharacterAttribute.Harmony, AttributeInfluenceRole.Principal, 12.5m),
                (CharacterAttribute.Vitality, AttributeInfluenceRole.Secondary, 5m));
        }

        Add(DerivedStatisticId.MaximumPosture, DerivedStatisticUnit.PosturePoints, 100m,
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Principal, 140m),
            (CharacterAttribute.Endurance, AttributeInfluenceRole.Secondary, 35m));
        Add(DerivedStatisticId.PostureRecoveryRate, DerivedStatisticUnit.PercentPerSecond, 5m,
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Principal, 2.4m),
            (CharacterAttribute.Agility, AttributeInfluenceRole.Secondary, 0.6m));
        Add(DerivedStatisticId.PostureStability, DerivedStatisticUnit.StructuralIndex, 100m,
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Principal, 60m),
            (CharacterAttribute.Strength, AttributeInfluenceRole.Secondary, 20m),
            (CharacterAttribute.Dexterity, AttributeInfluenceRole.Secondary, 20m));
        Add(DerivedStatisticId.PostureBreakResistance, DerivedStatisticUnit.ResistanceFraction, 0m,
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Secondary, 0.10m),
            (CharacterAttribute.Strength, AttributeInfluenceRole.Secondary, 0.05m));
        Add(DerivedStatisticId.PostureBreakPowerRating, DerivedStatisticUnit.RatingPoints, 100m,
            (CharacterAttribute.Rupture, AttributeInfluenceRole.Principal, 100m),
            (CharacterAttribute.Dexterity, AttributeInfluenceRole.Principal, 50m),
            (CharacterAttribute.Strength, AttributeInfluenceRole.Secondary, 25m));

        // Altered-state resistance and buildup are distinct ratings.
        Add(DerivedStatisticId.PoisonResistance, DerivedStatisticUnit.ResistanceRating, 0m,
            (CharacterAttribute.Endurance, AttributeInfluenceRole.Principal, 100m),
            (CharacterAttribute.Willpower, AttributeInfluenceRole.Principal, 50m),
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Secondary, 25m));
        Add(DerivedStatisticId.BleedResistance, DerivedStatisticUnit.ResistanceRating, 0m,
            (CharacterAttribute.Endurance, AttributeInfluenceRole.Principal, 75m),
            (CharacterAttribute.Willpower, AttributeInfluenceRole.Principal, 50m),
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Secondary, 25m),
            (CharacterAttribute.Strength, AttributeInfluenceRole.Secondary, 25m));
        Add(DerivedStatisticId.FreezeResistance, DerivedStatisticUnit.ResistanceRating, 0m,
            (CharacterAttribute.Endurance, AttributeInfluenceRole.Principal, 125m),
            (CharacterAttribute.Agility, AttributeInfluenceRole.Secondary, 50m));
        Add(DerivedStatisticId.PoisonBuildUp, DerivedStatisticUnit.BuildUpRating, 0m,
            (CharacterAttribute.Endurance, AttributeInfluenceRole.Principal, 75m),
            (CharacterAttribute.Willpower, AttributeInfluenceRole.Principal, 75m),
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Secondary, 25m));
        Add(DerivedStatisticId.BleedBuildUp, DerivedStatisticUnit.BuildUpRating, 0m,
            (CharacterAttribute.Endurance, AttributeInfluenceRole.Principal, 60m),
            (CharacterAttribute.Willpower, AttributeInfluenceRole.Principal, 60m),
            (CharacterAttribute.Strength, AttributeInfluenceRole.Secondary, 30m),
            (CharacterAttribute.Vitality, AttributeInfluenceRole.Secondary, 25m));
        Add(DerivedStatisticId.FreezeBuildUp, DerivedStatisticUnit.BuildUpRating, 0m,
            (CharacterAttribute.Endurance, AttributeInfluenceRole.Principal, 125m),
            (CharacterAttribute.Agility, AttributeInfluenceRole.Secondary, 50m));

        // Mobility values preserve the distinction between execution speed and spatial distance.
        Add(DerivedStatisticId.MovementSpeed, DerivedStatisticUnit.MetersPerSecond, 4m,
            (CharacterAttribute.Agility, AttributeInfluenceRole.Principal, 1m));
        Add(DerivedStatisticId.RunningSpeed, DerivedStatisticUnit.MetersPerSecond, 6.5m,
            (CharacterAttribute.Agility, AttributeInfluenceRole.Principal, 1.625m));
        Add(DerivedStatisticId.DodgeSpeed, DerivedStatisticUnit.MetersPerSecond, 7m,
            (CharacterAttribute.Agility, AttributeInfluenceRole.Principal, 1.4m),
            (CharacterAttribute.Rupture, AttributeInfluenceRole.Principal, 0.7m));
        Add(DerivedStatisticId.DodgeDistance, DerivedStatisticUnit.Meters, 2.5m,
            (CharacterAttribute.Agility, AttributeInfluenceRole.Principal, 0.6m),
            (CharacterAttribute.Rupture, AttributeInfluenceRole.Principal, 0.4m));
        Add(DerivedStatisticId.JumpSpeed, DerivedStatisticUnit.MetersPerSecond, 4.95m,
            (CharacterAttribute.Agility, AttributeInfluenceRole.Principal, 0.99m));
        if (selected.Contains(DerivedStatisticId.JumpHeight))
        {
            var jumpSpeed = values.Single(value => value.Id == DerivedStatisticId.JumpSpeed).Value;
            AddFixed(DerivedStatisticId.JumpHeight, DerivedStatisticUnit.Meters,
                (jumpSpeed * jumpSpeed) / (2m * GravityMetersPerSecondSquared));
        }

        Add(DerivedStatisticId.AttackSpeedMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            (CharacterAttribute.Agility, AttributeInfluenceRole.Principal, 0.25m),
            (CharacterAttribute.Strength, AttributeInfluenceRole.Secondary, 0.10m),
            (CharacterAttribute.Dexterity, AttributeInfluenceRole.Secondary, 0.15m));
        Add(DerivedStatisticId.ArtCastSpeedMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            (CharacterAttribute.Agility, AttributeInfluenceRole.Principal, 0.30m),
            (CharacterAttribute.Dexterity, AttributeInfluenceRole.Secondary, 0.20m));
        Add(DerivedStatisticId.ActionRecoverySpeedMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            (CharacterAttribute.Agility, AttributeInfluenceRole.Principal, 0.30m),
            (CharacterAttribute.Dexterity, AttributeInfluenceRole.Secondary, 0.20m));

        AddEqualWeighted(DerivedStatisticId.CriticalDamageMultiplier, DerivedStatisticUnit.Multiplier, 1.5m, 0.5m,
            AttributeInfluenceRole.Principal,
            CharacterAttribute.Strength, CharacterAttribute.Willpower, CharacterAttribute.Rupture);
        AddEqualWeighted(DerivedStatisticId.CounterAttackMultiplier, DerivedStatisticUnit.Multiplier, 1.25m, 0.75m,
            AttributeInfluenceRole.Principal,
            CharacterAttribute.Strength, CharacterAttribute.Willpower, CharacterAttribute.Rupture);
        Add(DerivedStatisticId.AttackPrecisionMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            (CharacterAttribute.Rupture, AttributeInfluenceRole.Principal, 0.15m),
            (CharacterAttribute.Dexterity, AttributeInfluenceRole.Principal, 0.15m));

        Add(DerivedStatisticId.MaximumCarryCapacity, DerivedStatisticUnit.CapacityUnits, 60m,
            (CharacterAttribute.Strength, AttributeInfluenceRole.Principal, 45m),
            (CharacterAttribute.Willpower, AttributeInfluenceRole.Principal, 45m));
        Add(DerivedStatisticId.WeaponCarryCapacity, DerivedStatisticUnit.CapacityUnits, 25m,
            (CharacterAttribute.Strength, AttributeInfluenceRole.Principal, 40m));
        Add(DerivedStatisticId.ArmorCarryCapacity, DerivedStatisticUnit.CapacityUnits, 30m,
            (CharacterAttribute.Strength, AttributeInfluenceRole.Principal, 40m));
        Add(DerivedStatisticId.AccessoryCarryCapacity, DerivedStatisticUnit.CapacityUnits, 15m,
            (CharacterAttribute.Strength, AttributeInfluenceRole.Principal, 20m));

        // Willpower's universal damage contribution remains owned by OffensiveDamageCalculator.
        // ArtPowerMultiplier intentionally excludes it to prevent applying the same bonus twice.
        Add(DerivedStatisticId.ArtPowerMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            (CharacterAttribute.Strength, AttributeInfluenceRole.Principal, 0.20m),
            (CharacterAttribute.Harmony, AttributeInfluenceRole.Principal, 0.20m));
        AddReduction(DerivedStatisticId.ArtEnergyCostMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            CharacterAttribute.Dexterity, AttributeInfluenceRole.Principal, 0.20m);
        Add(DerivedStatisticId.SpecialEffectPowerMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            (CharacterAttribute.Willpower, AttributeInfluenceRole.Principal, 0.25m),
            (CharacterAttribute.Harmony, AttributeInfluenceRole.Principal, 0.25m));
        Add(DerivedStatisticId.AppliedEffectDurationMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            (CharacterAttribute.Willpower, AttributeInfluenceRole.Principal, 0.25m),
            (CharacterAttribute.Harmony, AttributeInfluenceRole.Principal, 0.25m));
        AddReduction(DerivedStatisticId.NegativeStatusDurationMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            CharacterAttribute.Willpower, AttributeInfluenceRole.Principal, 0.20m);

        var explorationAttributes = Enum.GetValues<CharacterAttribute>();
        var discoveryBudgetPerAttribute = 0.20m / explorationAttributes.Length;
        var materialBudgetPerAttribute = 0.15m / explorationAttributes.Length;
        var gatheringBudgetPerAttribute = 0.20m / explorationAttributes.Length;
        Add(DerivedStatisticId.ItemDiscoveryMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            explorationAttributes.Select(attribute => (attribute, AttributeInfluenceRole.Secondary, discoveryBudgetPerAttribute)).ToArray());
        Add(DerivedStatisticId.MaterialDropChanceMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            explorationAttributes.Select(attribute => (attribute, AttributeInfluenceRole.Secondary, materialBudgetPerAttribute)).ToArray());
        Add(DerivedStatisticId.GatheringEfficiencyMultiplier, DerivedStatisticUnit.Multiplier, 1m,
            explorationAttributes.Select(attribute => (attribute, AttributeInfluenceRole.Secondary, gatheringBudgetPerAttribute)).ToArray());

        return values;
    }
}
