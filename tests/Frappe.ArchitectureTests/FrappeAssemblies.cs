using System.Reflection;

namespace Frappe.ArchitectureTests;

/// <summary>Every Frappe assembly a host loads, and every layer of every module.</summary>
internal static class FrappeAssemblies
{
    public static IReadOnlyList<Assembly> All { get; } = Load();

    private static List<Assembly> Load()
    {
        Dictionary<string, Assembly> seen = new(StringComparer.Ordinal);
        Queue<Assembly> pending = new([
            System.Reflection.Assembly.Load("Frappe.Api"),
            System.Reflection.Assembly.Load("Frappe.Worker"),
            System.Reflection.Assembly.Load("Frappe.Jobs"),
            System.Reflection.Assembly.Load("Frappe.Migrator"),
            .. PlatformAssemblies.PureModuleLayers,
            .. PlatformAssemblies.ModuleInfrastructure,
            .. PlatformAssemblies.ModulePresentation,
        ]);
        while (pending.TryDequeue(out var assembly))
        {
            if (!seen.TryAdd(assembly.GetName().Name!, assembly))
                continue;

            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name!.StartsWith("Frappe.", StringComparison.Ordinal))
                    pending.Enqueue(System.Reflection.Assembly.Load(reference));
            }
        }

        return [.. seen.Values];
    }
}
