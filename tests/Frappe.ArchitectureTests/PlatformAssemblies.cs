using System.Reflection;
using ArchUnitNET.Loader;
using Frappe.Hosting.Modules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Contracts;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;

namespace Frappe.ArchitectureTests;

internal static class PlatformAssemblies
{
    public static readonly Assembly Primitives = typeof(Result).Assembly;
    public static readonly Assembly Domain = typeof(IDomainEvent).Assembly;
    public static readonly Assembly ApplicationAbstractions = typeof(IInternalMessage).Assembly;
    public static readonly Assembly Contracts = typeof(IIntegrationEvent).Assembly;
    public static readonly Assembly Triggers = typeof(ITriggerPipeline).Assembly;
    public static readonly Assembly Http = typeof(RequestValidator).Assembly;

    /// <summary>Every module that ships, read from the list the hosts load, and the reference module.</summary>
    public static readonly IReadOnlyList<string> ModuleNames =
    [
        .. FrappeModules.All.Select(module => module.GetType().Assembly.GetName().Name!.Split('.')[1]),
        "Widgets",
    ];

    public static readonly IReadOnlyList<Assembly> ModuleDomain = Layer("Domain");

    /// <summary>The Application assembly of every module.</summary>
    public static readonly IReadOnlyList<Assembly> ModuleApplication = Layer("Application");

    /// <summary>The Contracts assembly of every module.</summary>
    public static readonly IReadOnlyList<Assembly> ModuleContracts = Layer("Contracts");

    /// <summary>The Infrastructure assembly of every module.</summary>
    public static readonly IReadOnlyList<Assembly> ModuleInfrastructure = Layer("Infrastructure");

    /// <summary>The Presentation assembly of every module.</summary>
    public static readonly IReadOnlyList<Assembly> ModulePresentation = Layer("Presentation");

    /// <summary>The layers of every module that reference no package.</summary>
    public static readonly IReadOnlyList<Assembly> PureModuleLayers =
    [
        .. ModuleDomain,
        .. ModuleApplication,
        .. ModuleContracts,
    ];

    public static readonly ArchUnitNET.Domain.Architecture Architecture = new ArchLoader()
        .LoadAssemblies(Primitives, Domain, ApplicationAbstractions, Contracts, Triggers, Http)
        .Build();

    private static Assembly[] Layer(string layer) =>
        [.. ModuleNames.Select(module => System.Reflection.Assembly.Load($"Frappe.{module}.{layer}"))];
}
