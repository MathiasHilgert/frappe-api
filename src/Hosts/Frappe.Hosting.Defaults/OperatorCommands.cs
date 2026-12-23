using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Frappe.Hosting.Defaults.Internal;
using Frappe.Hosting.Defaults.Internal.Identity;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Modules;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace Frappe.Hosting.Defaults;

/// <summary>
/// Runs one <see cref="IOperatorCommand"/> and ends: the host does not start, so nothing else of it runs. Whoever can
/// start a process with the settings of the host can already do anything with the platform; this gives nobody more.
/// </summary>
public static partial class OperatorCommands
{
    /// <summary>The code of an option the command does not take.</summary>
    private const string UnknownOptionCode = "platform.command.unknown_option";

    /// <summary>The option every command takes: who runs it. What they do is written down under that name.</summary>
    private const string Operator = "by";

    /// <summary>The other one: why. It is kept with what the command did.</summary>
    private const string Reason = "reason";

    /// <summary>The tenant it works in, for a command that works in one.</summary>
    private const string Tenant = "tenant";

    /// <summary>
    /// Whether the process was started to run a command: its first argument is a name, and not an option.
    /// </summary>
    public static bool IsRequested(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Length > 0 && args[0] is [not '-', ..];
    }

    /// <summary>
    /// Sends the logs to the error output: what a command shows is all there is on the standard one, for whoever reads it with
    /// another program or keeps it.
    /// </summary>
    public static void KeepLogsApart(ILoggingBuilder logging)
    {
        ArgumentNullException.ThrowIfNull(logging);
        logging.Services.Configure<ConsoleLoggerOptions>(options =>
            options.LogToStandardErrorThreshold = LogLevel.Trace
        );
    }

    /// <summary>Runs the command the arguments ask for. Gives the exit code: 0 when it was done.</summary>
    /// <param name="host">The host, which is not started.</param>
    /// <param name="args">What the process was started with.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <param name="output">Where what the command shows goes: the standard output, when it is not said.</param>
    public static async Task<int> RunAsync(
        IHost host,
        string[] args,
        CancellationToken cancellationToken,
        TextWriter? output = null
    )
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(args);
        var logger = LoggerOf(host);
        var (command, types) = Find(host, args[0]);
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

        var isInTenant = command.GetCustomAttribute<OperatorCommandAttribute>()!.InTenant;
        if (!TryReadTenant(options, isInTenant, out var tenant))
        {
            Log.NoTenant(logger, args[0], isInTenant ? "needs" : "takes no");
            return 1;
        }

        var invocation = new TriggerInvocation
        {
            Descriptor = TriggerDescriptor.Dispatching(TriggerKind.Operator, command, types),
            Principal = new SessionPrincipal(PrincipalKind.System, SubjectId: null, tenant)
            {
                Actor = Actor.Operator(name),
            },
            Reason = reason,
        };
        if (
            await TryRunAsync(host, args[0], invocation, command, options, cancellationToken)
            is not var (outcome, shown)
        )
            return 1;

        if (outcome.Status == TriggerStatus.Succeeded)
        {
            foreach (var line in shown)
                await (output ?? Console.Out).WriteLineAsync(line.AsMemory(), cancellationToken);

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

    private static ILogger LoggerOf(IHost host) =>
        host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(OperatorCommands));

    /// <summary>The command with that name, and what every module has, where its handler is.</summary>
    private static (Type? Command, Type[] Types) Find(IHost host, string name)
    {
        var types = host
            .Services.GetServices<ModuleDescriptor>()
            .SelectMany(module => module.Assemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .ToArray();
        var command = Array.Find(types, type =>
            string.Equals(type.GetCustomAttribute<OperatorCommandAttribute>()?.Name, name, StringComparison.Ordinal)
        );
        return (command, types);
    }

    private static async Task<bool> ExistsAsync(IHost host, TenantId tenant, CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        // One that is not active any more is looked at too: that is when somebody asks what happened.
        return await scope
            .ServiceProvider.GetRequiredService<ITenantDirectory>()
            .ExistsAsync(tenant, cancellationToken);
    }

    /// <summary>Runs it, and gives nothing when it broke: that is in the logs, and the process ends as with any failure.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The process ends with 1 and what broke is in the logs, as when it is refused."
    )]
    private static async Task<(TriggerOutcome<Result> Outcome, IReadOnlyList<string> Shown)?> TryRunAsync(
        IHost host,
        string name,
        TriggerInvocation invocation,
        Type command,
        Dictionary<string, string> options,
        CancellationToken cancellationToken
    )
    {
        try
        {
            // It would read as a business where nothing ever happened.
            if (invocation.Principal.TenantId is { } tenant && !await ExistsAsync(host, tenant, cancellationToken))
            {
                Log.UnknownTenant(LoggerOf(host), name);
                return null;
            }

            return await RunAsync(host, invocation, command, options, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            Log.Broke(LoggerOf(host), exception, name);
            return null;
        }
    }

    /// <summary>Runs it, and gives what it shows: only the lines of the attempt that ended it.</summary>
    private static async Task<(TriggerOutcome<Result> Outcome, IReadOnlyList<string> Shown)> RunAsync(
        IHost host,
        TriggerInvocation invocation,
        Type command,
        Dictionary<string, string> options,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<string> shown = [];
        var outcome = await host
            .Services.GetRequiredService<ITriggerPipeline>()
            .RunAsync(
                invocation,
                (scope, token) =>
                {
                    shown = scope.Services.GetRequiredService<OperatorOutput>().Lines;
                    var asked = (IOperatorCommand)ActivatorUtilities.CreateInstance(scope.Services, command);
                    return Unknown(asked, options) is { } unknown
                        ? ValueTask.FromResult<Result>(unknown)
                        : asked.Run(options, token);
                },
                value => TriggerVerdict.Of(value),
                cancellationToken
            );
        return (outcome, shown);
    }

    /// <summary>
    /// The options it does not take. One that is misspelt would otherwise do more than what was asked for, and nobody would
    /// notice.
    /// </summary>
    private static Error? Unknown(IOperatorCommand command, Dictionary<string, string> options)
    {
        FieldError[] unknown =
        [
            .. options
                .Keys.Except([.. command.Options, Operator, Reason, Tenant], StringComparer.Ordinal)
                .Select(name => new FieldError(name, UnknownOptionCode, "There is no such option.")),
        ];
        return unknown.Length == 0 ? null : Error.Validation(unknown);
    }

    /// <summary>Whether the tenant is said when the command works in one, and only then.</summary>
    private static bool TryReadTenant(Dictionary<string, string> options, bool isInTenant, out TenantId? tenant)
    {
        tenant = null;
        if (Given(options, Tenant) is not { } text)
            return !isInTenant && !options.ContainsKey(Tenant);

        if (!isInTenant || !Guid.TryParse(text, out var id) || id == Guid.Empty)
            return false;

        tenant = new TenantId(id);
        return true;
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
            Message = "{Command} {Needs} tenant: it is --tenant and its id, for a command that works in one."
        )]
        public static partial void NoTenant(ILogger logger, string command, string needs);

        [LoggerMessage(Level = LogLevel.Error, Message = "{Command}: there is no such tenant.")]
        public static partial void UnknownTenant(ILogger logger, string command);

        [LoggerMessage(Level = LogLevel.Error, Message = "{Command} broke, and nothing says how much it did.")]
        public static partial void Broke(ILogger logger, Exception exception, string command);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "There is no command {Command}, or its options are not written as --name value."
        )]
        public static partial void NotUnderstood(ILogger logger, string command);
    }
}
