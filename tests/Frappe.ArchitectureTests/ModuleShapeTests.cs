using System.Reflection;
using System.Text.RegularExpressions;
using Frappe.Hosting.Modules;
using Frappe.Platform.Contracts;
using Frappe.Platform.Domain;
using Frappe.Platform.Modules;

namespace Frappe.ArchitectureTests;

/// <summary>What a module shows to the rest of the system, and where its code lives.</summary>
public sealed partial class ModuleShapeTests
{
    private const BindingFlags Everything =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    [Test]
    public async Task EveryModuleLayer_ReferencesOnlyWhatTheMatrixAllows()
    {
        // The build refuses a forbidden project reference; this catches one that arrives through another project.
        List<string> forbidden = [];
        foreach (var module in PlatformAssemblies.ModuleNames)
        {
            var own = $"Frappe\\.{module}";
            Check("Domain", @"Frappe\.Platform\.(Domain|Primitives)");
            Check(
                "Application",
                $@"{own}\.(Domain|Contracts)|Frappe\.[A-Za-z0-9]+\.Contracts|Frappe\.Platform\.(Application\.Abstractions|Domain|Primitives)"
            );
            Check("Contracts", @"Frappe\.Platform\.(Contracts|Primitives)");
            Check(
                "Infrastructure",
                $@"{own}\.(Application|Domain|Contracts)|Frappe\.[A-Za-z0-9]+\.Contracts|Frappe\.Platform\..+"
            );
            Check(
                "Presentation",
                $@"{own}\.(Application|Domain|Contracts)|Frappe\.[A-Za-z0-9]+\.Contracts|Frappe\.Platform\.(?!Persistence|Messaging\.Nats).+"
            );

            void Check(string layer, string allowed) =>
                forbidden.AddRange(
                    System
                        .Reflection.Assembly.Load($"Frappe.{module}.{layer}")
                        .GetReferencedAssemblies()
                        .Select(reference => reference.Name!)
                        .Where(name => name.StartsWith("Frappe.", StringComparison.Ordinal))
                        .Where(name =>
                            !Regex.IsMatch(
                                name,
                                $@"\A({allowed})\z",
                                RegexOptions.ExplicitCapture,
                                TimeSpan.FromSeconds(1)
                            )
                        )
                        .Select(name => $"{module}.{layer} -> {name}")
                );
        }

        await Assert.That(forbidden).IsEmpty();
    }

    [Test]
    public async Task DomainApplicationAndContracts_ReferenceNoPackageAndNoSharedFramework()
    {
        // A logger is one of the things this keeps out: the platform logs, a handler does not.
        var offenders = PlatformAssemblies.PureModuleLayers.SelectMany(assembly =>
            assembly
                .GetReferencedAssemblies()
                .Select(reference => reference.Name!)
                .Where(name =>
                    !name.StartsWith("Frappe.", StringComparison.Ordinal)
                    && !name.StartsWith("System.", StringComparison.Ordinal)
                    && name is not ("System" or "netstandard" or "mscorlib")
                )
                .Select(name => $"{assembly.GetName().Name} -> {name}")
        );

        await Assert.That(offenders.ToArray()).IsEmpty();
    }

    [Test]
    public async Task OnlyContractsAndTheModuleClass_ArePublic()
    {
        Assembly[] hidden =
        [
            .. PlatformAssemblies.ModuleDomain,
            .. PlatformAssemblies.ModuleApplication,
            .. PlatformAssemblies.ModulePresentation,
            .. PlatformAssemblies.ModuleInfrastructure,
        ];

        var visible = hidden
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => !typeof(IModule).IsAssignableFrom(type));

        await Assert.That(visible.Select(type => type.FullName).ToArray()).IsEmpty();
        foreach (var infrastructure in PlatformAssemblies.ModuleInfrastructure)
            await Assert.That(infrastructure.GetExportedTypes()).HasSingleItem();
    }

    [Test]
    public async Task Contracts_HoldOnlyFacadesRecordsEventsAndCommands()
    {
        var strangers = PlatformAssemblies
            .ModuleContracts.SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => !IsContract(type));

        await Assert.That(strangers.Select(type => type.FullName).ToArray()).IsEmpty();
    }

    [Test]
    public async Task Contracts_AreMadeOfPrimitivesAndOtherContracts()
    {
        // A typed id, a value object or a domain event in a contract ties other modules to this one's domain.
        var leaks = PlatformAssemblies
            .ModuleContracts.SelectMany(assembly => assembly.GetExportedTypes())
            .SelectMany(type =>
                type.GetProperties()
                    .Select(property => property.PropertyType)
                    .Concat(
                        type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public)
                            .SelectMany(method =>
                                method
                                    .GetParameters()
                                    .Select(parameter => parameter.ParameterType)
                                    .Append(method.ReturnType)
                            )
                    )
                    .SelectMany(Flatten)
                    .Where(used => !IsPrimitiveOrContract(used))
                    .Select(used => $"{type.Name}: {used.Name}")
            );

        await Assert.That(leaks.Distinct(StringComparer.Ordinal).ToArray()).IsEmpty();
    }

    [Test]
    public async Task EveryModuleOnDisk_IsInTheListTheHostsLoad()
    {
        var folder = Path.Combine(Source.Root, "src", "Modules");
        var onDisk = Directory.Exists(folder)
            ? Directory.EnumerateDirectories(folder).Select(path => Path.GetFileName(path)).ToArray()
            : [];

        var listed = FrappeModules.All.Select(module => module.GetType().Assembly.GetName().Name!.Split('.')[1]);

        await Assert.That(listed.ToArray()).IsEquivalentTo(onDisk);
    }

    [Test]
    public async Task EveryPresentationUseCase_HasItsApplicationFolder()
    {
        List<string> orphans = [];
        foreach (var module in PlatformAssemblies.ModuleNames)
        {
            var root = Source.Module(module);
            var presentation = Path.Combine(root, $"Frappe.{module}.Presentation");
            orphans.AddRange(
                Source
                    .Files(presentation)
                    .Select(file => Path.GetRelativePath(presentation, Path.GetDirectoryName(file)!))
                    .Where(folder => folder is not "." && !folder.StartsWith("Properties", StringComparison.Ordinal))
                    .Distinct(StringComparer.Ordinal)
                    .Where(folder => !Directory.Exists(Path.Combine(root, $"Frappe.{module}.Application", folder)))
                    .Select(folder => $"{module}: {folder}")
            );
        }

        await Assert.That(orphans).IsEmpty();
    }

    [Test]
    public async Task Presentation_NeverTouchesAnEntityOrAnAggregate()
    {
        var entities = PlatformAssemblies
            .ModuleDomain.SelectMany(assembly => assembly.GetTypes())
            .Where(IsEntity)
            .Select(type => type.FullName!)
            .ToHashSet(StringComparer.Ordinal);

        var touched = PlatformAssemblies.ModulePresentation.SelectMany(References.Types).Where(entities.Contains);

        await Assert.That(entities).IsNotEmpty();
        await Assert.That(touched.ToArray()).IsEmpty();
    }

    [Test]
    public async Task Ids_AreTyped_OnEntitiesAndInEverythingAHandlerReceives()
    {
        var domain = PlatformAssemblies.ModuleDomain.SelectMany(assembly => assembly.GetTypes()).Where(IsEntity);
        var messages = PlatformAssemblies
            .ModuleApplication.SelectMany(assembly => assembly.GetTypes())
            .Where(Handlers.IsCommandOrQuery);
        var ports = PlatformAssemblies
            .ModuleApplication.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsInterface)
            .SelectMany(type => type.GetMethods())
            .SelectMany(method =>
                method
                    .GetParameters()
                    .Where(parameter => IsRawId(parameter.Name!, parameter.ParameterType))
                    .Select(parameter => $"{method.DeclaringType!.Name}.{method.Name}({parameter.Name})")
            );

        var raw = domain
            .Concat(messages)
            .SelectMany(type =>
                type.GetProperties(Everything)
                    .Where(property => IsRawId(property.Name, property.PropertyType))
                    .Select(property => $"{type.Name}.{property.Name}")
            )
            .Concat(ports);

        await Assert.That(raw.ToArray()).IsEmpty();
    }

    internal static bool IsEntity(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Entity<>))
                return true;
        }

        return false;
    }

    private static bool IsContract(Type type) =>
        type.IsInterface
            ? type.Name.EndsWith("Facade", StringComparison.Ordinal)
            : type.IsEnum
                || typeof(IIntegrationEvent).IsAssignableFrom(type)
                || typeof(IIntegrationCommand).IsAssignableFrom(type)
                || type.GetMethod("<Clone>$") is not null;

    private static IEnumerable<Type> Flatten(Type type)
    {
        if (type.IsArray)
            return Flatten(type.GetElementType()!);

        return type.IsGenericType
            ? [type.GetGenericTypeDefinition(), .. type.GetGenericArguments().SelectMany(Flatten)]
            : [type];
    }

    private static bool IsPrimitiveOrContract(Type type)
    {
        var name = type.Assembly.GetName().Name!;
        return name.StartsWith("System.", StringComparison.Ordinal)
            || name is "Frappe.Platform.Primitives" or "Frappe.Platform.Contracts"
            || ContractsAssembly().IsMatch(name);
    }

    private static bool IsRawId(string name, Type type)
    {
        var plain = Nullable.GetUnderlyingType(type) ?? type;
        return name.EndsWith("Id", StringComparison.OrdinalIgnoreCase)
            && (plain == typeof(Guid) || plain == typeof(int) || plain == typeof(long))
            && !name.EndsWith("TenantId", StringComparison.Ordinal);
    }

    [GeneratedRegex(
        @"\AFrappe\.[A-Za-z0-9]+\.Contracts\z",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex ContractsAssembly();
}
