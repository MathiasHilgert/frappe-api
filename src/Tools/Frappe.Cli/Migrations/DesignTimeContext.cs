using System.Diagnostics;
using Frappe.Cli.Modules;
using Frappe.Platform.Persistence;
using Frappe.Platform.Persistence.Migrations;

namespace Frappe.Cli.Migrations;

/// <summary>A module's own <c>DbContext</c>, built and loaded on demand. It never connects to a database.</summary>
internal static class DesignTimeContext
{
    private const string NeverOpened = "Host=design-time";

    public static async Task<ModuleDbContext> LoadAsync(
        string module,
        string project,
        CancellationToken cancellationToken
    )
    {
        var assemblyName = Path.GetFileName(project);
        await BuildAsync(project, cancellationToken);
        var assembly = ModuleAssembly.Load(Path.Combine(project, "bin", "Debug", "net11.0", assemblyName + ".dll"));
        var contextType = assembly
            .GetTypes()
            .SingleOrDefault(type => type.IsSubclassOf(typeof(ModuleDbContext)) && !type.IsAbstract)
            ?? throw new InvalidOperationException($"{assemblyName} must hold exactly one ModuleDbContext.");

#pragma warning disable CA1308 // A module's schema is its name in lower case; this is not a normalization for comparison.
        var schema = module.ToLowerInvariant();
#pragma warning restore CA1308
        return ModuleDbContextFactory.Create(contextType, schema, NeverOpened);
    }

    private static async Task BuildAsync(string project, CancellationToken cancellationToken)
    {
        // The build's own output goes to the error stream: the command's result may be piped into a file. The packages of a
        // module are left beside it: a type that holds one of theirs is loaded only when they are found.
        string[] arguments = ["build", project, "--nologo", "-v", "quiet", "-p:CopyLocalLockFileAssemblies=true"];
        ProcessStartInfo start = new("dotnet", arguments) { UseShellExecute = false, RedirectStandardOutput = true };
        using var build = Process.Start(start)!;
        var output = await build.StandardOutput.ReadToEndAsync(cancellationToken);
        await build.WaitForExitAsync(cancellationToken);
        if (build.ExitCode == 0)
            return;

        await Console.Error.WriteLineAsync(output.AsMemory(), cancellationToken);
        throw new InvalidOperationException($"{Path.GetFileName(project)} does not build.");
    }
}
