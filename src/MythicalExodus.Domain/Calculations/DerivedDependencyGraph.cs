namespace MythicalExodus.Domain.Calculations;

/// <summary>
/// Immutable dependency index used to determine which derived projections become
/// stale after an authoritative input changes. The graph does not recalculate values.
/// </summary>
public sealed class DerivedDependencyGraph
{
    private readonly IReadOnlyDictionary<DependencyNodeId, DerivedDependencyRule> _rules;
    private readonly IReadOnlyDictionary<DependencyNodeId, DependencyNodeId[]> _dependents;

    public DerivedDependencyGraph(IEnumerable<DerivedDependencyRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        var byOutput = new Dictionary<DependencyNodeId, DerivedDependencyRule>();
        var reverse = new Dictionary<DependencyNodeId, List<DependencyNodeId>>();

        foreach (var rule in rules)
        {
            ArgumentNullException.ThrowIfNull(rule);
            if (!byOutput.TryAdd(rule.Output, rule))
                throw new ArgumentException($"A dependency rule for output '{rule.Output}' is already registered.", nameof(rules));

            foreach (var dependency in rule.Dependencies)
            {
                if (!reverse.TryGetValue(dependency, out var outputs))
                {
                    outputs = [];
                    reverse.Add(dependency, outputs);
                }

                outputs.Add(rule.Output);
            }
        }

        _rules = new System.Collections.ObjectModel.ReadOnlyDictionary<DependencyNodeId, DerivedDependencyRule>(byOutput);
        _dependents = new System.Collections.ObjectModel.ReadOnlyDictionary<DependencyNodeId, DependencyNodeId[]>(
            reverse.ToDictionary(
                pair => pair.Key,
                pair => pair.Value.OrderBy(item => item.Value, StringComparer.Ordinal).ToArray()));
    }

    public IReadOnlyCollection<DependencyNodeId> Outputs =>
        Array.AsReadOnly(_rules.Keys.OrderBy(item => item.Value, StringComparer.Ordinal).ToArray());

    public IReadOnlyList<DependencyNodeId> GetDependencies(DependencyNodeId output) =>
        _rules.TryGetValue(output, out var rule)
            ? rule.Dependencies
            : throw new KeyNotFoundException($"No derived dependency rule exists for '{output}'.");

    /// <summary>
    /// Returns the transitive set of derived outputs affected by changed inputs.
    /// A derived output is also treated as a changed node for downstream projections.
    /// Results are unique and ordinally sorted for deterministic consumers.
    /// </summary>
    public IReadOnlyList<DependencyNodeId> GetAffectedOutputs(IEnumerable<DependencyNodeId> changedNodes)
    {
        ArgumentNullException.ThrowIfNull(changedNodes);

        var visited = new HashSet<DependencyNodeId>();
        var affected = new HashSet<DependencyNodeId>();
        var pending = new Queue<DependencyNodeId>(
            changedNodes
                .Where(item => item.IsValid)
                .Distinct()
                .OrderBy(item => item.Value, StringComparer.Ordinal));

        while (pending.TryDequeue(out var changed))
        {
            if (!visited.Add(changed) || !_dependents.TryGetValue(changed, out var outputs))
                continue;

            foreach (var output in outputs)
            {
                if (affected.Add(output))
                    pending.Enqueue(output);
            }
        }

        return Array.AsReadOnly(affected.OrderBy(item => item.Value, StringComparer.Ordinal).ToArray());
    }
}
