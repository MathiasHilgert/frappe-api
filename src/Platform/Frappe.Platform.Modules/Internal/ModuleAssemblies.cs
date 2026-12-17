using System.Reflection;

namespace Frappe.Platform.Modules.Internal;

/// <summary>Finds the assemblies of a module from its <see cref="IModule"/> class, by the project naming convention.</summary>
internal static class ModuleAssemblies
{
    private const string InfrastructureSuffix = ".Infrastructure";

    private static readonly string[] OtherLayers = ["Application", "Contracts", "Domain", "Presentation"];

    public static IReadOnlyList<Assembly> Of(IModule module)
    {
        var infrastructure = module.GetType().Assembly;
        var name = infrastructure.GetName().Name!;
        if (!name.EndsWith(InfrastructureSuffix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The IModule class {module.GetType().FullName} must live in the module's Infrastructure project."
            );
        }

        // Loaded by name: the compiler drops a reference no code of Infrastructure uses, and nothing would say that the
        // module's contracts were never scanned.
        var prefix = name[..^InfrastructureSuffix.Length] + ".";
        return [infrastructure, .. OtherLayers.Select(layer => TryLoad(prefix + layer)).OfType<Assembly>()];
    }

    private static Assembly? TryLoad(string name)
    {
        try
        {
            return Assembly.Load(new AssemblyName(name));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }
}
