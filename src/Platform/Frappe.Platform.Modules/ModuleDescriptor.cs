using System.Reflection;
using System.Resources;
using Frappe.Platform.Modules.Internal;

namespace Frappe.Platform.Modules;

/// <summary>A module loaded into the host.</summary>
/// <param name="Name">The module's name.</param>
/// <param name="Assemblies">The module's assemblies.</param>
public sealed record ModuleDescriptor(string Name, IReadOnlyList<Assembly> Assemblies)
{
    private const string Extension = ".resources";

    /// <summary>What a module is made of, for whoever looks at it without loading it into a host.</summary>
    public static ModuleDescriptor Of(IModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        return new(module.Name, ModuleAssemblies.Of(module));
    }

    /// <summary>
    /// The files where the module writes one kind of texts of the system, found by how their name ends:
    /// <c>AuditTexts</c>, <c>ErrorTexts</c>.
    /// </summary>
    public IEnumerable<ResourceManager> TextFiles(string kind) =>
        from assembly in Assemblies
        from name in assembly.GetManifestResourceNames()
        where name.EndsWith(kind + Extension, StringComparison.Ordinal)
        select new ResourceManager(name[..^Extension.Length], assembly);
}
