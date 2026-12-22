using System.Reflection;
using Frappe.Hosting.Defaults.Internal.Identity;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Modules;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Frappe.Hosting.Defaults;

/// <summary>
/// Runs one <see cref="IOperatorCommand"/> and ends: the host does not start, so nothing else of it runs. Whoever can
/// start a process with the settings of the host can already do anything with the platform; this gives nobody more.
/// </summary>
public static partial class OperatorCommands
{
    /// <summary>The option every command takes: who runs it. What they do is written down under that name.</summary>
    private const string Operator = "by";

    /// <summary>The other one: why. It is kept with what the command did.</summary>
    private const string Reason = "reason";

    /// <summary>
    /// Whether the process was started to run a command: its first argument is a name, and not an option.
    /// </summary>
    public static bool IsRequested(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Length > 0 && args[0] is [not '-', ..];
    }

    /// <summary>Runs the command the arguments ask for. Gives the exit code: 0 when it was done.</summary>
    public static async Task<int> RunAsync(IHost host, string[] args, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(args);
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(OperatorCommands));
        var types = host
            .Services.GetServices<ModuleDescriptor>()
            .SelectMany(module => module.Assemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .ToArray();
        var command = Array.Find(types, type =>
            string.Equals(type.GetCustomAttribute<OperatorCommandAttribute>()?.Name, args[0], StringComparison.Ordinal)
        );
        if (command is null || Options(args) is not { } options)
        {
            Log.NotUnderstood(logger, args[0]);
            return 1;
        }

        if (Given(options, Operator) is not { } name || Given(options, Reason) is not { } reason)
        {
            Log.Unexplained(logger, args[0]);
            return 1;
        }

        var outcome = await host
            .Services.GetRequiredService<ITriggerPipeline>()
            .RunAsync(
                new TriggerInvocation
                {
                    Descriptor = TriggerDescriptor.Dispatching(TriggerKind.Operator, command, types),
                    Principal = new SessionPrincipal(PrincipalKind.System, SubjectId: null, TenantId: null)
                    {
                        Actor = Actor.Operator(name),
                    },
                    Reason = reason,
                },
                (scope, token) =>
                    ((IOperatorCommand)ActivatorUtilities.CreateInstance(scope.Services, command)).Run(options, token),
                value => TriggerVerdict.Of(value),
                cancellationToken
            );
        if (outcome.Status == TriggerStatus.Succeeded)
        {
            Log.Done(logger, args[0]);
            return 0;
        }

        var error = outcome.Error ?? (outcome.Value is { IsFailure: true } failed ? failed.Error : null);
        Log.Refused(logger, args[0], error?.Code ?? outcome.Status.ToString(), Explain(error));
        return 1;
    }

    /// <summary><c>--reason stolen --by Ana</c> as pairs, or nothing when it is written in another way.</summary>
    private static Dictionary<string, string>? Options(string[] args)
    {
        Dictionary<string, string> options = new(StringComparer.Ordinal);
        for (var index = 1; index < args.Length; index += 2)
        {
            var isPair = args[index].StartsWith("--", StringComparison.Ordinal) && index + 1 < args.Length;
            if (!isPair || !options.TryAdd(args[index][2..], args[index + 1]))
                return null;
        }

        return options;
    }

    private static string? Given(Dictionary<string, string> options, string name) =>
        options.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    private static string? Explain(Error? error) =>
        error is { FieldErrors.Count: > 0 }
            ? string.Join(' ', error.FieldErrors.Select(field => $"{field.Field}: {field.Detail}"))
            : error?.Message;

    // Who it is about is not written: the options may name a person.
    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "{Command}: done.")]
        public static partial void Done(ILogger logger, string command);

        [LoggerMessage(Level = LogLevel.Error, Message = "{Command} was refused with {Code}. {Detail}")]
        public static partial void Refused(ILogger logger, string command, string code, string? detail);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "{Command} does not say who runs it and why: add --by and a name, and --reason and a text."
        )]
        public static partial void Unexplained(ILogger logger, string command);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "There is no command {Command}, or its options are not written as --name value."
        )]
        public static partial void NotUnderstood(ILogger logger, string command);
    }
}
