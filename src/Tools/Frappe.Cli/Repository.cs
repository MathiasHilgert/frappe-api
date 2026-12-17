namespace Frappe.Cli;

/// <summary>Locates things in the repository the tool runs in.</summary>
internal static class Repository
{
    private const string Solution = "Frappe.slnx";

    /// <summary>The repository root: the nearest folder at or above the current one that holds the solution.</summary>
    public static string Root()
    {
        for (
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            folder is not null;
            folder = folder.Parent
        )
        {
            if (File.Exists(Path.Combine(folder.FullName, Solution)))
                return folder.FullName;
        }

        throw new InvalidOperationException($"{Solution} was not found: run frappe inside the repository.");
    }

    /// <summary>The Infrastructure project folder of a module, wherever modules may live.</summary>
    public static string InfrastructureOf(string root, string module)
    {
        var project = $"Frappe.{module}.Infrastructure";
        string[] candidates =
        [
            Path.Combine(root, "src", "Modules", module, project),
            Path.Combine(root, "tests", "Reference", module, project),
        ];

        return candidates.FirstOrDefault(Directory.Exists)
            ?? throw new InvalidOperationException($"The module '{module}' has no {project} project.");
    }
}
