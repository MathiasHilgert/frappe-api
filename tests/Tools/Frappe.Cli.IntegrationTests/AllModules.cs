using Frappe.Cli.Modules;
using Frappe.Hosting.Modules;
using Frappe.Platform.Modules;
using Frappe.Widgets.Infrastructure;

namespace Frappe.Cli.IntegrationTests;

/// <summary>Every module that ships, and the reference module.</summary>
internal static class AllModules
{
    public static IReadOnlyList<IModule> List { get; } = [.. FrappeModules.All, new WidgetsModule()];

    public static IReadOnlyList<ModuleDescriptor> Descriptors { get; } = LoadedModules.Describe(List);
}
