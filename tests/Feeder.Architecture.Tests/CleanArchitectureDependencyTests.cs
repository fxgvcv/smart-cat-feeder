using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;
using Feeder.Application;
using Feeder.Domain;
using Feeder.Functions.Commands;
using Feeder.Functions.Ingestion;
using Feeder.Infrastructure;
using Feeder.Mcp;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Feeder.Architecture.Tests;

public sealed class CleanArchitectureDependencyTests
{
    private static readonly ArchUnitNET.Domain.Architecture Architecture = new ArchLoader()
        .LoadAssemblies(
            typeof(DomainAssemblyMarker).Assembly,
            typeof(ApplicationAssemblyMarker).Assembly,
            typeof(InfrastructureAssemblyMarker).Assembly,
            typeof(IngestionAssemblyMarker).Assembly,
            typeof(CommandsAssemblyMarker).Assembly,
            typeof(McpAssemblyMarker).Assembly)
        .Build();

    // Coverage instrumentation injects identically named tracker types into every assembly.
    // Those artifacts are not product dependencies, so the rules ignore them.
    private static readonly IObjectProvider<IType> DomainLayer = TypesIn(typeof(DomainAssemblyMarker).Assembly, "Domain");

    private static readonly IObjectProvider<IType> ApplicationLayer =
        TypesIn(typeof(ApplicationAssemblyMarker).Assembly, "Application");

    private static readonly IObjectProvider<IType> InfrastructureLayer =
        TypesIn(typeof(InfrastructureAssemblyMarker).Assembly, "Infrastructure");

    private static readonly IObjectProvider<IType> IngestionEntry =
        TypesIn(typeof(IngestionAssemblyMarker).Assembly, "Ingestion");

    private static readonly IObjectProvider<IType> CommandsEntry =
        TypesIn(typeof(CommandsAssemblyMarker).Assembly, "Commands");

    private static readonly IObjectProvider<IType> McpEntry =
        TypesIn(typeof(McpAssemblyMarker).Assembly, "MCP");

    private static readonly IObjectProvider<IType> SolutionAssembliesExceptDomain =
        Types().That().Are(ApplicationLayer)
            .Or().Are(InfrastructureLayer)
            .Or().Are(IngestionEntry)
            .Or().Are(CommandsEntry)
            .Or().Are(McpEntry)
            .As("solution assemblies other than Domain");

    private static readonly IObjectProvider<IType> SolutionAssembliesExceptDomainAndApplication =
        Types().That().Are(InfrastructureLayer)
            .Or().Are(IngestionEntry)
            .Or().Are(CommandsEntry)
            .Or().Are(McpEntry)
            .As("solution assemblies other than Domain and Application");

    private static readonly IObjectProvider<IType> EntryPoints =
        Types().That().Are(IngestionEntry).Or().Are(CommandsEntry).Or().Are(McpEntry).As("entry points");

    private static readonly IObjectProvider<IType> InnerLayers =
        Types().That().Are(DomainLayer).Or().Are(ApplicationLayer).Or().Are(InfrastructureLayer)
            .As("Domain, Application, and Infrastructure");

    private static readonly IObjectProvider<IType> TechnologyNamespaces =
        Types(true).That()
            .ResideInNamespaceOrBelow("Azure")
            .Or().ResideInNamespaceOrBelow("Microsoft.Azure")
            .Or().ResideInNamespaceOrBelow("Microsoft.EntityFrameworkCore")
            .As("Azure or Entity Framework types");

    private static readonly IObjectProvider<IType> ConfigurationOrHostingNamespaces =
        Types(true).That()
            .ResideInNamespaceOrBelow("Microsoft.Extensions.Configuration")
            .Or().ResideInNamespaceOrBelow("Microsoft.Extensions.Hosting")
            .As("Microsoft.Extensions.Configuration or Microsoft.Extensions.Hosting types");

    [Fact]
    public void DomainDoesNotDependOnOtherSolutionAssemblies()
    {
        Types().That().Are(DomainLayer).Should()
            .NotDependOnAny(SolutionAssembliesExceptDomain)
            .Because("Feeder.Domain is the core and must not depend on any other solution assembly, so business rules stay free of Application, Infrastructure, and entry points.")
            .Check(Architecture);
    }

    [Fact]
    public void ApplicationDependsOnlyOnDomainAmongSolutionAssemblies()
    {
        Types().That().Are(ApplicationLayer).Should()
            .NotDependOnAny(SolutionAssembliesExceptDomainAndApplication)
            .Because("Feeder.Application may depend on Feeder.Domain only among solution assemblies, so use cases orchestrate the domain without taking Infrastructure or entry-point types.")
            .Check(Architecture);
    }

    [Fact]
    public void DomainAndApplicationDoNotDependOnInfrastructure()
    {
        Types().That().Are(DomainLayer).Or().Are(ApplicationLayer).Should()
            .NotDependOnAny(InfrastructureLayer)
            .Because("Feeder.Domain and Feeder.Application must not depend on Feeder.Infrastructure, because adapters implement Application ports and technology stays behind those ports.")
            .Check(Architecture);
    }

    [Fact]
    public void NoAssemblyDependsOnEntryPoints()
    {
        const string because =
            "entry points are the edges of the solution: no assembly may depend on Feeder.Functions.Ingestion, Feeder.Functions.Commands, or Feeder.Mcp.";

        Types().That().Are(InnerLayers).Should()
            .NotDependOnAny(EntryPoints)
            .Because(because)
            .Check(Architecture);

        Types().That().Are(IngestionEntry).Should()
            .NotDependOnAny(Types().That().Are(CommandsEntry).Or().Are(McpEntry).As("Commands or MCP"))
            .Because(because)
            .Check(Architecture);

        Types().That().Are(CommandsEntry).Should()
            .NotDependOnAny(Types().That().Are(IngestionEntry).Or().Are(McpEntry).As("Ingestion or MCP"))
            .Because(because)
            .Check(Architecture);

        Types().That().Are(McpEntry).Should()
            .NotDependOnAny(Types().That().Are(IngestionEntry).Or().Are(CommandsEntry).As("Ingestion or Commands"))
            .Because(because)
            .Check(Architecture);
    }

    [Fact]
    public void DomainAndApplicationDoNotUseTechnologyNamespaces()
    {
        Types().That().Are(DomainLayer).Or().Are(ApplicationLayer).Should()
            .NotDependOnAny(TechnologyNamespaces)
            .Because("Feeder.Domain and Feeder.Application must not use types from Azure.*, Microsoft.Azure.*, or Microsoft.EntityFrameworkCore.*, because technology stays in Infrastructure.")
            .Check(Architecture);
    }

    [Fact]
    public void DomainAndApplicationDoNotDependOnConfigurationOrHosting()
    {
        Types().That().Are(DomainLayer).Or().Are(ApplicationLayer).Should()
            .NotDependOnAny(ConfigurationOrHostingNamespaces)
            .Because("Feeder.Domain and Feeder.Application must not depend on Microsoft.Extensions.Configuration* or Microsoft.Extensions.Hosting*, because configuration binding and host startup stay in Infrastructure.")
            .Check(Architecture);
    }

    private static IObjectProvider<IType> TypesIn(System.Reflection.Assembly assembly, string description) =>
        Types().That()
            .ResideInAssembly(assembly)
            .And().DoNotResideInNamespaceOrBelow("Microsoft.CodeCoverage")
            .As(description);
}
