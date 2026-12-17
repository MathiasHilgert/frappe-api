using System.Reflection;
using System.Runtime.Loader;

namespace Frappe.Cli.Modules;

internal static class ModuleAssembly
{
    /// <summary>Loads a built assembly; its own dependencies resolve from the folder it was built into.</summary>
    public static Assembly Load(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            var candidate = Path.Combine(folder, name.Name + ".dll");
            return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
        };
        return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
    }
}
