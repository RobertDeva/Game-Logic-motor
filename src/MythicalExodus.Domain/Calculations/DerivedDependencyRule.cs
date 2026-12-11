namespace MythicalExodus.Domain.Calculations;

/// <summary>
/// Declares that a derived output depends on the listed input or derived nodes.
/// It contains dependency metadata only; it does not execute a calculation.
/// </summary>
public sealed class DerivedDependencyRule
{
    private readonly DependencyNodeId[] _dependencies;
    private readonly IReadOnlyList<DependencyNodeId> _readOnlyDependencies;

    public DerivedDependencyRule(
        DependencyNodeId output,
        IEnumerable<DependencyNodeId> dependencies)
    {
        if (!output.IsValid)
            throw new ArgumentException("A valid output node is required.", nameof(output));
        ArgumentNullException.ThrowIfNull(dependencies);

        _dependencies = dependencies.Distinct().OrderBy(item => item.Value, StringComparer.Ordinal).ToArray();
        if (_dependencies.Any(item => !item.IsValid))
            throw new ArgumentException("Dependency nodes must have valid identifiers.", nameof(dependencies));

        Output = output;
        _readOnlyDependencies = Array.AsReadOnly(_dependencies);
    }

    public DependencyNodeId Output { get; }
    public IReadOnlyList<DependencyNodeId> Dependencies => _readOnlyDependencies;
}
