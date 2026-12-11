using MythicalExodus.Domain.Calculations;

namespace MythicalExodus.Domain.Tests.Calculations;

public sealed class DerivedDependencyGraphTests
{
    [Fact]
    public void ChangedInput_InvalidatesOnlyDirectAndTransitiveDependents()
    {
        var input = new DependencyNodeId("input:strength");
        var first = new DependencyNodeId("projection:attack");
        var second = new DependencyNodeId("projection:damage");
        var unrelated = new DependencyNodeId("projection:mana");

        var graph = new DerivedDependencyGraph([
            new(first, [input]),
            new(second, [first]),
            new(unrelated, [new DependencyNodeId("input:harmony")])
        ]);

        var affected = graph.GetAffectedOutputs([input]);

        Assert.Equal(new[] { first, second }.OrderBy(item => item.Value), affected);
        Assert.DoesNotContain(unrelated, affected);
    }

    [Fact]
    public void DuplicateOutputRule_IsRejected()
    {
        var output = new DependencyNodeId("projection:attack");
        var input = new DependencyNodeId("input:strength");

        Assert.Throws<ArgumentException>(() => new DerivedDependencyGraph([
            new(output, [input]),
            new(output, [input])
        ]));
    }

    [Fact]
    public void CyclicGraph_StillTerminatesAndReturnsEachOutputOnce()
    {
        var first = new DependencyNodeId("projection:first");
        var second = new DependencyNodeId("projection:second");
        var input = new DependencyNodeId("input:source");
        var graph = new DerivedDependencyGraph([
            new(first, [input, second]),
            new(second, [first])
        ]);

        var affected = graph.GetAffectedOutputs([input]);

        Assert.Equal(2, affected.Count);
        Assert.Contains(first, affected);
        Assert.Contains(second, affected);
    }
}
