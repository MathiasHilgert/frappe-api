using System.Reflection;
using ArchUnitNET.TUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Frappe.ArchitectureTests;

public sealed class BuildingBlockReferenceTests
{
    public static IEnumerable<Assembly> PureAssemblies() =>
        [
            PlatformAssemblies.Primitives,
            PlatformAssemblies.Domain,
            PlatformAssemblies.ApplicationAbstractions,
            PlatformAssemblies.Contracts,
            .. PlatformAssemblies.PureModuleLayers,
        ];

    [Test]
    public void Primitives_Always_DependOnNoOtherBuildingBlock()
    {
        var others = Types()
            .That()
            .ResideInAssembly(
                PlatformAssemblies.Domain,
                PlatformAssemblies.ApplicationAbstractions,
                PlatformAssemblies.Contracts
            );

        var rule = Types().That().ResideInAssembly(PlatformAssemblies.Primitives).Should().NotDependOnAny(others);

        rule.Check(PlatformAssemblies.Architecture);
    }

    [Test]
    public void Domain_Always_DependsOnlyOnPrimitives()
    {
        var others = Types()
            .That()
            .ResideInAssembly(PlatformAssemblies.ApplicationAbstractions, PlatformAssemblies.Contracts);

        var rule = Types().That().ResideInAssembly(PlatformAssemblies.Domain).Should().NotDependOnAny(others);

        rule.Check(PlatformAssemblies.Architecture);
    }

    [Test]
    public void Contracts_Always_CarryNoDomainAndNoApplication()
    {
        var others = Types()
            .That()
            .ResideInAssembly(PlatformAssemblies.Domain, PlatformAssemblies.ApplicationAbstractions);

        var rule = Types().That().ResideInAssembly(PlatformAssemblies.Contracts).Should().NotDependOnAny(others);

        rule.Check(PlatformAssemblies.Architecture);
    }

    [Test]
    public void ApplicationAbstractions_Always_DoNotDependOnContracts()
    {
        var contracts = Types().That().ResideInAssembly(PlatformAssemblies.Contracts);

        var rule = Types()
            .That()
            .ResideInAssembly(PlatformAssemblies.ApplicationAbstractions)
            .Should()
            .NotDependOnAny(contracts);

        rule.Check(PlatformAssemblies.Architecture);
    }

    [Test]
    [MethodDataSource(nameof(PureAssemblies))]
    public async Task PureBuildingBlock_Always_ReferencesOnlyTheAllowedBclAndBuildingBlocks(Assembly assembly)
    {
        var references = assembly.GetReferencedAssemblies().Select(reference => reference.Name!);

        var thirdParty = references
            .Where(name => !IsBcl(name) && !IsBuildingBlock(name) && !IsItsModule(assembly, name))
            .ToArray();

        await Assert.That(thirdParty).IsEmpty();
    }

    [Test]
    public async Task Presentation_Never_ReachesEntityFrameworkOrNpgsql()
    {
        // The reference matrix forbids the packages; this also catches them arriving through another project.
        var reachable = PlatformAssemblies.ModulePresentation.SelectMany(Closure).Distinct(StringComparer.Ordinal);

        var forbidden = reachable.Where(name =>
            name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
            || name.StartsWith("Npgsql", StringComparison.Ordinal)
            || name.EndsWith(".Infrastructure", StringComparison.Ordinal)
        );

        await Assert.That(forbidden.ToArray()).IsEmpty();
    }

    [Test]
    public async Task QueryHandlers_Never_UseRepositories()
    {
        var offenders = PlatformAssemblies
            .PureModuleLayers.SelectMany(assembly => assembly.GetTypes())
            .Where(type =>
                type.GetInterfaces()
                    .Any(contract =>
                        contract.IsGenericType
                        && contract.GetGenericTypeDefinition()
                            == typeof(Frappe.Platform.Application.Abstractions.IQueryHandler<,>)
                    )
            )
            .Where(type =>
                type.GetConstructors()
                    .SelectMany(constructor => constructor.GetParameters())
                    .Any(parameter => parameter.ParameterType.Name.EndsWith("Repository", StringComparison.Ordinal))
            );

        await Assert.That(offenders.Select(type => type.Name).ToArray()).IsEmpty();
    }

    [Test]
    public async Task Http_Always_ReferencesOnlyPrimitivesAndTheSharedFramework()
    {
        // Problem Details are ASP.NET Core types, so the shared framework is allowed; no package and no other
        // building block is.
        var references = PlatformAssemblies.Http.GetReferencedAssemblies().Select(reference => reference.Name!);

        var others = references
            .Where(name => !IsBcl(name) && name is not "Frappe.Platform.Primitives")
            .Where(name => !IsInTheAspNetCoreSharedFramework(name))
            .ToArray();

        await Assert.That(others).IsEmpty();
    }

    [Test]
    public async Task Triggers_Always_KnowNothingAboutHttpOrIntegrationContracts()
    {
        var references = PlatformAssemblies.Triggers.GetReferencedAssemblies().Select(reference => reference.Name!);

        var forbidden = references.Where(name => name is "Frappe.Platform.Http" or "Frappe.Platform.Contracts");

        await Assert.That(forbidden.ToArray()).IsEmpty();
    }

    /// <summary>The names of every Frappe or third-party assembly an assembly reaches, directly or not.</summary>
    private static IEnumerable<string> Closure(Assembly root)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        Queue<Assembly> pending = new([root]);
        while (pending.TryDequeue(out var assembly))
        {
            foreach (var reference in assembly.GetReferencedAssemblies().Where(reference => !IsBcl(reference.Name!)))
            {
                if (seen.Add(reference.Name!) && reference.Name!.StartsWith("Frappe.", StringComparison.Ordinal))
                    pending.Enqueue(System.Reflection.Assembly.Load(reference));
            }
        }

        return seen;
    }

    // System.Text.Json ships with the BCL but is a serialization concern: pure layers carry none of its attributes.
    private static bool IsBcl(string name) =>
        name is "netstandard" or "mscorlib" or "System"
        || (
            name.StartsWith("System.", StringComparison.Ordinal)
            && !name.StartsWith("System.Text.Json", StringComparison.Ordinal)
        );

    /// <summary>Whether an assembly ships in the ASP.NET Core shared framework itself, not in a package.</summary>
    private static bool IsInTheAspNetCoreSharedFramework(string name)
    {
        var framework = Path.GetDirectoryName(typeof(Microsoft.AspNetCore.Http.HttpContext).Assembly.Location)!;
        return framework.Contains("Microsoft.AspNetCore.App", StringComparison.Ordinal)
            && File.Exists(Path.Combine(framework, name + ".dll"));
    }

    /// <summary>Whether a module's assembly refers to another project of its module, or to any module's contracts.</summary>
    private static bool IsItsModule(Assembly assembly, string name)
    {
        var own = string.Join('.', assembly.GetName().Name!.Split('.')[..2]) + ".";
        return own is not "Frappe.Platform."
            && (
                name.StartsWith(own, StringComparison.Ordinal)
                || (
                    name.StartsWith("Frappe.", StringComparison.Ordinal)
                    && name.EndsWith(".Contracts", StringComparison.Ordinal)
                )
            );
    }

    private static bool IsBuildingBlock(string name) =>
        name
            is "Frappe.Platform.Primitives"
                or "Frappe.Platform.Domain"
                or "Frappe.Platform.Application.Abstractions"
                or "Frappe.Platform.Contracts";
}
