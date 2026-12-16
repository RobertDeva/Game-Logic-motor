using System.Reflection;
using MythicalExodus.Application.Combat;
using MythicalExodus.Domain.Characters;
using MythicalExodus.Headless.Combat;
using MythicalExodus.Infrastructure.Persistence;

namespace MythicalExodus.Domain.Tests.Architecture;

public sealed class ArchitectureBoundaryTests
{
    [Fact]
    public void Domain_DoesNotReferenceAnotherProductAssembly()
    {
        Assert.Empty(ProductReferences(typeof(PlayerCharacter).Assembly));
    }

    [Fact]
    public void Application_ReferencesOnlyDomainWithinTheProduct()
    {
        Assert.Equal(
            new[] { "MythicalExodus.Domain" },
            ProductReferences(typeof(CombatantRegistrationService).Assembly));
    }

    [Fact]
    public void Infrastructure_ReferencesApplicationDomainAndIndependentSaveContractsButNotTheHost()
    {
        Assert.Equal(
            new[]
            {
                "MythicalExodus.Application",
                "MythicalExodus.Domain",
                "MythicalExodus.SaveSystem"
            },
            ProductReferences(typeof(JsonCombatTemporalStateStore).Assembly));
    }

    [Fact]
    public void Headless_IsTheOutermostCompositionLayer()
    {
        Assert.Equal(
            new[]
            {
                "MythicalExodus.Application",
                "MythicalExodus.Domain",
                "MythicalExodus.Infrastructure"
            },
            ProductReferences(typeof(HeadlessCombatRuntime).Assembly));
    }

    private static string[] ProductReferences(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("MythicalExodus.", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
}
