namespace Frappe.Architecture.Tests;

/// <summary>Where the modules live in the repository the tests were built from.</summary>
internal static class Repository
{
    /// <summary>The directories under <c>src/Modules</c>, one per module; none when it does not exist yet.</summary>
    public static List<string> ModuleDirectories()
    {
        var modules = new DirectoryInfo(Path.Combine(Root().FullName, "src", "Modules"));
        return modules.Exists ? [.. modules.GetDirectories().Select(directory => directory.Name)] : [];
    }

    /// <summary>
    /// The names of the production projects (and so of the assemblies) under <paramref name="directory"/>, relative to the root: a
    /// <c>*Tests</c> project there tests the module and is not part of it.
    /// </summary>
    public static List<string> ProjectsUnder(string directory)
    {
        var root = new DirectoryInfo(Path.Combine(Root().FullName, directory));
        return root.Exists
            ? [.. root.EnumerateFiles("*.csproj", SearchOption.AllDirectories)
                .Select(project => Path.GetFileNameWithoutExtension(project.Name))
                .Where(name => !name.EndsWith("Tests", StringComparison.Ordinal))]
            : [];
    }

    private static DirectoryInfo Root()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Frappe.slnx")))
        {
            root = root.Parent ?? throw new InvalidOperationException("No Frappe.slnx above the test binaries.");
        }

        return root;
    }
}
