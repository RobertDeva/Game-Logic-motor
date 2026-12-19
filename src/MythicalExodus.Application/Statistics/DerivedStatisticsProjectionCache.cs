using MythicalExodus.Domain.Calculations;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Domain.Primitives;
using MythicalExodus.Domain.Statistics;

namespace MythicalExodus.Application.Statistics;

/// <summary>Result of creating or updating one entity's derived-statistics projection.</summary>
public sealed class DerivedStatisticsProjectionUpdate
{
    public DerivedStatisticsProjectionUpdate(
        long revision,
        IEnumerable<DerivedStatisticId> recalculatedStatistics,
        DerivedStatisticsSnapshot snapshot)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(revision);
        ArgumentNullException.ThrowIfNull(recalculatedStatistics);
        ArgumentNullException.ThrowIfNull(snapshot);

        Revision = revision;
        RecalculatedStatistics = Array.AsReadOnly(recalculatedStatistics.Distinct().OrderBy(item => item).ToArray());
        Snapshot = snapshot;
    }

    public long Revision { get; }
    public IReadOnlyList<DerivedStatisticId> RecalculatedStatistics { get; }
    public DerivedStatisticsSnapshot Snapshot { get; }
}

/// <summary>
/// Maintains rebuildable per-entity derived-statistics projections. An attribute update
/// recalculates only the outputs selected by the dependency graph; unrelated cached
/// values retain their previous immutable value objects.
/// </summary>
public sealed class DerivedStatisticsProjectionCache
{
    private readonly object _gate = new();
    private readonly Dictionary<EntityId, ProjectionEntry> _entries = [];
    private readonly DerivedStatisticsCalculator _calculator;

    public DerivedStatisticsProjectionCache(DerivedStatisticsCalculator? calculator = null)
    {
        _calculator = calculator ?? new DerivedStatisticsCalculator();
    }

    public DerivedStatisticsProjectionUpdate Register(EntityId entityId, CharacterAttributes attributes)
    {
        Validate(entityId, attributes);

        lock (_gate)
        {
            if (_entries.ContainsKey(entityId))
                throw new InvalidOperationException($"A derived-statistics projection for '{entityId}' is already registered.");

            var snapshot = _calculator.Calculate(attributes);
            var entry = new ProjectionEntry(
                attributes,
                snapshot.Values.ToDictionary(pair => pair.Key, pair => pair.Value),
                DerivedStatisticsDependencyGraph.Create(snapshot));
            _entries.Add(entityId, entry);

            return new DerivedStatisticsProjectionUpdate(
                entry.Revision,
                Enum.GetValues<DerivedStatisticId>(),
                snapshot);
        }
    }

    /// <summary>
    /// Returns the existing projection when attributes are unchanged, otherwise updates
    /// only statistics affected by the changed attributes and their derived dependencies.
    /// </summary>
    public DerivedStatisticsProjectionUpdate GetOrUpdate(EntityId entityId, CharacterAttributes attributes)
    {
        Validate(entityId, attributes);

        lock (_gate)
        {
            if (!_entries.TryGetValue(entityId, out var entry))
                return RegisterUnderLock(entityId, attributes);

            return UpdateUnderLock(entry, attributes);
        }
    }

    public DerivedStatisticsProjectionUpdate Update(EntityId entityId, CharacterAttributes attributes)
    {
        Validate(entityId, attributes);

        lock (_gate)
        {
            if (!_entries.TryGetValue(entityId, out var entry))
                throw new KeyNotFoundException($"No derived-statistics projection is registered for '{entityId}'.");

            return UpdateUnderLock(entry, attributes);
        }
    }

    /// <summary>
    /// Calculates a candidate projection without changing the registered cache entry.
    /// Use this before a durable transaction; call GetOrUpdate only after that transaction commits.
    /// </summary>
    public DerivedStatisticsSnapshot Preview(CharacterAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        return _calculator.Calculate(attributes);
    }

    public DerivedStatisticsProjectionUpdate Get(EntityId entityId)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(entityId, out var entry))
                throw new KeyNotFoundException($"No derived-statistics projection is registered for '{entityId}'.");

            return CreateUpdate(entry, []);
        }
    }

    public bool Remove(EntityId entityId)
    {
        lock (_gate)
            return _entries.Remove(entityId);
    }

    private DerivedStatisticsProjectionUpdate RegisterUnderLock(EntityId entityId, CharacterAttributes attributes)
    {
        var snapshot = _calculator.Calculate(attributes);
        var entry = new ProjectionEntry(
            attributes,
            snapshot.Values.ToDictionary(pair => pair.Key, pair => pair.Value),
            DerivedStatisticsDependencyGraph.Create(snapshot));
        _entries.Add(entityId, entry);

        return new DerivedStatisticsProjectionUpdate(
            entry.Revision,
            Enum.GetValues<DerivedStatisticId>(),
            snapshot);
    }

    private DerivedStatisticsProjectionUpdate UpdateUnderLock(
        ProjectionEntry entry,
        CharacterAttributes attributes)
    {
        var changedAttributes = Enum.GetValues<CharacterAttribute>()
            .Where(attribute => entry.Attributes[attribute] != attributes[attribute])
            .ToArray();

        if (changedAttributes.Length == 0)
            return CreateUpdate(entry, []);

        var changedNodes = changedAttributes.Select(DerivedStatisticsDependencyGraph.AttributeNode);
        var affectedNodes = entry.DependencyGraph.GetAffectedOutputs(changedNodes).ToHashSet();
        var affectedStatistics = Enum.GetValues<DerivedStatisticId>()
            .Where(statistic => affectedNodes.Contains(DerivedStatisticsDependencyGraph.StatisticNode(statistic)))
            .ToArray();

        var recalculated = _calculator.CalculateSelected(attributes, affectedStatistics);
        foreach (var pair in recalculated)
            entry.Values[pair.Key] = pair.Value;

        entry.Attributes = attributes;
        entry.Revision = checked(entry.Revision + 1);

        return CreateUpdate(entry, affectedStatistics);
    }

    private static DerivedStatisticsProjectionUpdate CreateUpdate(
        ProjectionEntry entry,
        IEnumerable<DerivedStatisticId> recalculated)
    {
        var snapshot = new DerivedStatisticsSnapshot(entry.Values.Values);
        return new DerivedStatisticsProjectionUpdate(entry.Revision, recalculated, snapshot);
    }

    private static void Validate(EntityId entityId, CharacterAttributes attributes)
    {
        if (entityId.IsEmpty)
            throw new ArgumentException("A projection requires a valid entity identifier.", nameof(entityId));
        ArgumentNullException.ThrowIfNull(attributes);
    }

    private sealed class ProjectionEntry(
        CharacterAttributes attributes,
        Dictionary<DerivedStatisticId, DerivedStatisticValue> values,
        DerivedDependencyGraph dependencyGraph)
    {
        public CharacterAttributes Attributes { get; set; } = attributes;
        public Dictionary<DerivedStatisticId, DerivedStatisticValue> Values { get; } = values;
        public DerivedDependencyGraph DependencyGraph { get; } = dependencyGraph;
        public long Revision { get; set; }
    }
}
