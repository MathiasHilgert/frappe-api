using System.Diagnostics;
using System.Reflection;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Cli.Modules;

/// <summary>
/// The modules every host loads, read the way a host reads them. They are built and loaded on demand, not
/// referenced, so a module that does not compile never stops the tool that could repair it.
/// </summary>
internal static class LoadedModules
{
    private const string Project = "Frappe.Hosting.Modules";
    private const string ListType = Project + ".FrappeModules";

    public static async Task<IReadOnlyList<ModuleDescriptor>> LoadAsync(
        string root,
        CancellationToken cancellationToken
    )
    {
        var project = Path.Combine(root, "src", "Hosts", Project);
        await BuildAsync(project, cancellationToken);
        var assembly = ModuleAssembly.Load(Path.Combine(project, "bin", "Debug", "net11.0", Project + ".dll"));
        var modules = assembly
            .GetType(ListType, throwOnError: true)!
            .GetProperty("All", BindingFlags.Public | BindingFlags.Static)!
            .GetValue(null);
        return Describe((IReadOnlyList<IModule>)modules!);
    }

    /// <summary>Registers the modules in a throwaway collection: settings are read only when a host starts.</summary>
    public static IReadOnlyList<ModuleDescriptor> Describe(IEnumerable<IModule> modules) =>
        [
            .. new ServiceCollection()
                .AddModules(new ConfigurationBuilder().Build(), modules)
                .Select(service => service.ImplementationInstance)
                .OfType<ModuleDescriptor>()
                .OrderBy(module => module.Name, StringComparer.Ordinal),
        ];

    private static async Task BuildAsync(string project, CancellationToken cancellationToken)
    {
        // The build's own output goes to the error stream: the command's result may be piped into a file.
        var start = new ProcessStartInfo("dotnet", ["build", project, "--nologo", "-v", "quiet"])
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
        };
        using var build = Process.Start(start)!;
        var output = await build.StandardOutput.ReadToEndAsync(cancellationToken);
        await build.WaitForExitAsync(cancellationToken);
        if (build.ExitCode == 0)
            return;

        await Console.Error.WriteLineAsync(output.AsMemory(), cancellationToken);
        throw new InvalidOperationException($"{Path.GetFileName(project)} does not build.");
    }
}
