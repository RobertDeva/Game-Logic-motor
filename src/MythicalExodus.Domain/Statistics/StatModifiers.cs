using MythicalExodus.Domain.Primitives;

namespace MythicalExodus.Domain.Statistics;

/// <summary>Explicit operation applied to one derived statistic.</summary>
public enum StatModifierOperation
{
    AddFlat,
    AddPercentage,
    Multiply,
    Override
}

/// <summary>
/// Immutable modifier independent from permanent primary attributes. Percentage
/// magnitude is a fraction (0.10 means +10%); order is supplied by the owning source.
/// </summary>
public sealed record StatModifier
{
    public StatModifier(
        ContentId id,
        ContentId sourceId,
        DerivedStatisticId target,
        StatModifierOperation operation,
        decimal magnitude,
        int order)
    {
        if (!id.IsValid)
            throw new ArgumentException("A valid modifier identifier is required.", nameof(id));
        if (!sourceId.IsValid)
            throw new ArgumentException("A valid modifier source identifier is required.", nameof(sourceId));
        if (!Enum.IsDefined(target))
            throw new ArgumentOutOfRangeException(nameof(target));
        if (!Enum.IsDefined(operation))
            throw new ArgumentOutOfRangeException(nameof(operation));

        Id = id;
        SourceId = sourceId;
        Target = target;
        Operation = operation;
        Magnitude = magnitude;
        Order = order;
    }

    public ContentId Id { get; }
    public ContentId SourceId { get; }
    public DerivedStatisticId Target { get; }
    public StatModifierOperation Operation { get; }
    public decimal Magnitude { get; }
    public int Order { get; }
}

/// <summary>
/// Immutable, deterministically ordered set of modifiers. Equal order values are
/// resolved by ordinal modifier ID; no implicit stacking groups or caps are applied.
/// </summary>
public sealed class StatModifierSet
{
    private readonly IReadOnlyList<StatModifier> _modifiers;

    public static StatModifierSet Empty { get; } = new([]);

    public StatModifierSet(IEnumerable<StatModifier> modifiers)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        var materialized = modifiers.ToArray();
        if (materialized.Any(modifier => modifier is null))
            throw new ArgumentException("A modifier set cannot contain null entries.", nameof(modifiers));
        if (materialized.Select(modifier => modifier.Id).Distinct().Count() != materialized.Length)
            throw new ArgumentException("Modifier identifiers must be unique within a set.", nameof(modifiers));

        _modifiers = Array.AsReadOnly(materialized
            .OrderBy(modifier => modifier.Order)
            .ThenBy(modifier => modifier.Id.Value, StringComparer.Ordinal)
            .ToArray());
    }

    public IReadOnlyList<StatModifier> Modifiers => _modifiers;
}

/// <summary>One auditable application of a modifier to a derived value.</summary>
public sealed record StatModifierApplication(
    ContentId ModifierId,
    ContentId SourceId,
    StatModifierOperation Operation,
    decimal Magnitude,
    int Order,
    decimal InputValue,
    decimal OutputValue);

/// <summary>Base derived value plus the ordered modifier applications and final value.</summary>
public sealed class ModifiedDerivedStatisticValue
{
    private readonly IReadOnlyList<StatModifierApplication> _applications;

    internal ModifiedDerivedStatisticValue(
        DerivedStatisticValue baseStatistic,
        decimal value,
        IEnumerable<StatModifierApplication> applications)
    {
        BaseStatistic = baseStatistic;
        Value = value;
        _applications = Array.AsReadOnly(applications.ToArray());
    }

    public DerivedStatisticValue BaseStatistic { get; }
    public DerivedStatisticId Id => BaseStatistic.Id;
    public DerivedStatisticUnit Unit => BaseStatistic.Unit;
    public decimal BaseValue => BaseStatistic.Value;
    public decimal Value { get; }
    public IReadOnlyList<StatModifierApplication> Applications => _applications;
}

/// <summary>
/// Immutable modified projection. It retains the original base snapshot and never
/// writes modifiers back into CharacterAttributes or the pure base calculator.
/// </summary>
public sealed class ModifiedDerivedStatisticsSnapshot
{
    private readonly IReadOnlyDictionary<DerivedStatisticId, ModifiedDerivedStatisticValue> _values;

    internal ModifiedDerivedStatisticsSnapshot(
        DerivedStatisticsSnapshot baseSnapshot,
        IEnumerable<ModifiedDerivedStatisticValue> values)
    {
        BaseSnapshot = baseSnapshot ?? throw new ArgumentNullException(nameof(baseSnapshot));
        var dictionary = values.ToDictionary(value => value.Id);
        if (dictionary.Count != Enum.GetValues<DerivedStatisticId>().Length)
            throw new ArgumentException("A modified snapshot must contain every derived statistic.", nameof(values));
        _values = new System.Collections.ObjectModel.ReadOnlyDictionary<DerivedStatisticId, ModifiedDerivedStatisticValue>(dictionary);
    }

    public DerivedStatisticsSnapshot BaseSnapshot { get; }
    public IReadOnlyDictionary<DerivedStatisticId, ModifiedDerivedStatisticValue> Values => _values;

    public ModifiedDerivedStatisticValue this[DerivedStatisticId id] =>
        _values.TryGetValue(id, out var value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown derived statistic.");

    public decimal Get(DerivedStatisticId id) => this[id].Value;
}

/// <summary>
/// Applies an explicit ordered modifier set to a pure derived-statistics snapshot.
/// No automatic caps, rounding, source stacking or duration rules are introduced.
/// </summary>
public sealed class DerivedStatisticsModifierComposer
{
    public ModifiedDerivedStatisticsSnapshot Compose(
        DerivedStatisticsSnapshot baseSnapshot,
        StatModifierSet modifiers)
    {
        ArgumentNullException.ThrowIfNull(baseSnapshot);
        ArgumentNullException.ThrowIfNull(modifiers);

        var modifiedValues = new List<ModifiedDerivedStatisticValue>(baseSnapshot.Values.Count);
        foreach (var baseStatistic in baseSnapshot.Values.Values.OrderBy(value => value.Id))
        {
            var current = baseStatistic.Value;
            var applications = new List<StatModifierApplication>();

            foreach (var modifier in modifiers.Modifiers.Where(item => item.Target == baseStatistic.Id))
            {
                var input = current;
                current = Apply(current, modifier);
                applications.Add(new StatModifierApplication(
                    modifier.Id,
                    modifier.SourceId,
                    modifier.Operation,
                    modifier.Magnitude,
                    modifier.Order,
                    input,
                    current));
            }

            modifiedValues.Add(new ModifiedDerivedStatisticValue(baseStatistic, current, applications));
        }

        return new ModifiedDerivedStatisticsSnapshot(baseSnapshot, modifiedValues);
    }

    private static decimal Apply(decimal current, StatModifier modifier) =>
        modifier.Operation switch
        {
            StatModifierOperation.AddFlat => current + modifier.Magnitude,
            StatModifierOperation.AddPercentage => current + (current * modifier.Magnitude),
            StatModifierOperation.Multiply => current * modifier.Magnitude,
            StatModifierOperation.Override => modifier.Magnitude,
            _ => throw new ArgumentOutOfRangeException(nameof(modifier), modifier.Operation, "Unknown modifier operation.")
        };
}
