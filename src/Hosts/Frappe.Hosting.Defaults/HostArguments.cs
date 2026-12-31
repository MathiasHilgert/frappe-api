using System.Reflection;
using System.Text;
using Frappe.Platform.Modules;
using Frappe.Platform.Triggers;

namespace Frappe.Hosting.Defaults;

/// <summary>
/// What a host may be started with: settings, the probe and, in the Jobs host, a command. The framework takes no notice
/// of any other argument, and the host would start next to the one that already works.
/// </summary>
public static class HostArguments
{
    private const string Prefix = "--";

    /// <summary>
    /// What the names of the settings of the telemetry start with. They are the ones of its standard, and have no
    /// section.
    /// </summary>
    private const string OfTheTelemetry = "OTEL_";

    /// <summary>The settings with no section that the framework reads before any other.</summary>
    private static readonly HashSet<string> OfTheHost = new(StringComparer.OrdinalIgnoreCase)
    {
        "environment",
        "contentRoot",
        "applicationName",
        "urls",
        "http_ports",
        "https_ports",
        "AllowedHosts",
    };

    private static readonly HashSet<string> Help = new(StringComparer.Ordinal) { "--help", "-h", "help" };

    /// <summary>What a host that runs no command has.</summary>
    private static readonly SortedDictionary<string, bool> None = new(StringComparer.Ordinal);

    /// <summary>Answers whoever asks for help, or for something this host does not know.</summary>
    /// <param name="args">What the process was started with.</param>
    /// <param name="role">Which host it is.</param>
    /// <param name="modules">Every module, whose commands the Jobs host runs.</param>
    /// <returns>The code to end with, or nothing when the host has to go on.</returns>
    public static async Task<int?> AnswerAsync(string[] args, HostRole role, IEnumerable<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(modules);
        if (args.Length == 0)
            return null;

        var commands = role == HostRole.Jobs ? CommandsOf(modules) : None;

        // What follows the name of a command is judged by the command: its reason may say anything, also "help".
        var isCommand = commands.ContainsKey(args[0]);
        var unknown = isCommand && args.Length == 2 ? args[1] : FindUnknown(args);
        if (unknown is not null && Help.Contains(unknown))
        {
            await Console.Out.WriteLineAsync(Usage(role, commands));
            return 0;
        }

        if (isCommand || unknown is null)
            return null;

        var what = role == HostRole.Jobs && OperatorCommands.IsRequested(args) ? "command" : "argument";
        await Console.Error.WriteLineAsync(
            $"There is no {what} {unknown}, and nothing was started.\n\n{Usage(role, commands)}"
        );
        return 1;
    }

    /// <summary>
    /// The first one that is no setting. A name with no section is of one only when a host reads it: the framework
    /// takes any other in silence, and whoever asked the Migrator for <c>--dry-run=true</c> would have it migrate.
    /// </summary>
    private static string? FindUnknown(string[] args)
    {
        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            var name = argument.StartsWith(Prefix, StringComparison.Ordinal) ? argument[Prefix.Length..] : string.Empty;
            var equals = name.IndexOf('=', StringComparison.Ordinal);

            // The tests of a host write every one of its settings, and with them each section, which is empty by
            // itself.
            if (equals > 0 && equals == name.Length - 1 && IsSectionOf(args, name[..equals]))
                continue;

            var isNamed = IsSetting(equals < 0 ? name : name[..equals]);
            if (isNamed && equals > 0)
                continue;

            var hasValue = index + 1 < args.Length && !args[index + 1].StartsWith(Prefix, StringComparison.Ordinal);
            if (!isNamed || !hasValue)
                return equals < 0 ? argument : argument[..(Prefix.Length + equals)];

            index++;
        }

        return null;
    }

    private static bool IsSectionOf(string[] args, string name) =>
        args.Any(argument => argument.StartsWith($"{Prefix}{name}:", StringComparison.Ordinal));

    private static bool IsSetting(string name) =>
        name.Contains(':', StringComparison.Ordinal)
        || OfTheHost.Contains(name)
        || name.StartsWith(OfTheTelemetry, StringComparison.OrdinalIgnoreCase);

    private static SortedDictionary<string, bool> CommandsOf(IEnumerable<IModule> modules)
    {
        SortedDictionary<string, bool> commands = new(StringComparer.Ordinal);
        var declared = modules
            .SelectMany(module => ModuleDescriptor.Of(module).Assemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .Select(type => type.GetCustomAttribute<OperatorCommandAttribute>())
            .OfType<OperatorCommandAttribute>();
        foreach (var command in declared)
            commands[command.Name] = command.InTenant;

        return commands;
    }

    private static string Usage(HostRole role, SortedDictionary<string, bool> commands)
    {
        StringBuilder text = new();
        text.Append("With no argument it starts. It also takes:\n");
        text.Append("  --Section:Key=value   a setting, as in appsettings.json\n");
        if (role != HostRole.Migrator)
            text.Append(
                "  --probe               asks the one that works on this machine whether it is ready, and ends\n"
            );

        text.Append("  --help                says this, and ends");
        if (commands.Count == 0)
            return text.ToString();

        text.Append("\n\nOr a command, which runs and ends. Each needs --by, who runs it, and --reason, why:");
        foreach (var (name, isInTenant) in commands)
            text.Append("\n  ").Append(name).Append(isInTenant ? " --tenant <id>" : string.Empty);

        return text.ToString();
    }
}
