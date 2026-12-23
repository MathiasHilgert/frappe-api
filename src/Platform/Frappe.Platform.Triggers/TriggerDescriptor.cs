using System.Reflection;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Platform.Triggers;

/// <summary>
/// What the pipeline knows about a trigger before it runs, read once from the message and the handler the
/// trigger injects. Nothing sits between a trigger and its handler; the pipeline wraps the trigger itself.
/// </summary>
public sealed record TriggerDescriptor
{
    public required TriggerKind Kind { get; init; }

    /// <summary>A stable, bounded name for telemetry: the trigger's type name.</summary>
    public required string Name { get; init; }

    /// <summary>The command or query the trigger dispatches.</summary>
    public required Type Message { get; init; }

    /// <summary>The message's single policy; <see langword="null"/> is denied.</summary>
    public PolicyAttribute? Policy { get; init; }

    /// <summary>Whether the caller must have proven who they are a moment ago.</summary>
    public bool RequiresStepUp { get; init; }

    /// <summary>The ports named by <see cref="RequiresAttribute{T}"/> on the message.</summary>
    public IReadOnlyList<Type> RequiredDependencies { get; init; } = [];

    /// <summary>A query runs in a read-only transaction.</summary>
    public bool IsReadOnly { get; init; }

    /// <summary>A query that is answered only once the audit says who asked.</summary>
    public bool IsDelicateRead => IsReadOnly && Message.IsDefined(typeof(AuditedAttribute), inherit: false);

    /// <summary>Whether somebody comes in, goes out or proves who they are with it.</summary>
    public bool IsOfSession => Message.GetCustomAttribute<AuditedAttribute>(inherit: false)?.Kind == AuditKind.Session;

    /// <summary>The handler is marked <see cref="ExternalEffectAttribute"/> and runs with no ambient unit of work.</summary>
    public bool IsExternalEffect => KeyRetention is not null;

    /// <summary>For an external side effect, how long the provider remembers the idempotency key of a call.</summary>
    public TimeSpan? KeyRetention { get; init; }

    /// <summary>The module the trigger belongs to; <see langword="null"/> for a platform trigger.</summary>
    public string? Module { get; init; }

    /// <summary>The inbox consumer name of a message trigger.</summary>
    public string? Consumer { get; init; }

    /// <summary>Error codes a message trigger declares as already handled: they count as success.</summary>
    public IReadOnlySet<string> AlreadyHandledCodes { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Reads the descriptor of a trigger that dispatches <paramref name="message"/> to <paramref name="handler"/>.</summary>
    public static TriggerDescriptor For(TriggerKind kind, string name, Type message, Type handler)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(handler);

        return new TriggerDescriptor
        {
            Kind = kind,
            Name = name,
            Message = message,
            Module = ModuleOf(handler.Assembly),
            Policy = message.GetCustomAttributes<PolicyAttribute>(inherit: false).SingleOrDefault(),
            RequiresStepUp = message.IsDefined(typeof(StepUpAttribute), inherit: false),
            RequiredDependencies =
            [
                .. message
                    .GetCustomAttributes(inherit: false)
                    .Select(attribute => attribute.GetType())
                    .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(RequiresAttribute<>))
                    .Select(type => type.GetGenericArguments()[0]),
            ],
            IsReadOnly = message
                .GetInterfaces()
                .Any(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IQuery<>)),
            KeyRetention = handler.GetCustomAttribute<ExternalEffectAttribute>(inherit: false) is { } effect
                ? TimeSpan.FromHours(effect.KeyRetentionHours)
                : null,
        };
    }

    /// <summary>
    /// Reads the descriptor of a trigger class that injects the handler it dispatches to, as a subscriber or a job
    /// does. One that injects none is its own handler.
    /// </summary>
    public static TriggerDescriptor Dispatching(TriggerKind kind, Type trigger, IEnumerable<Type> candidates)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(candidates);
        var contract = trigger
            .GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .Select(parameter => parameter.ParameterType)
            .FirstOrDefault(type =>
                type.IsGenericType
                && (
                    type.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
                    || type.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
                )
            );
        var message = contract?.GetGenericArguments()[0] ?? trigger;
        var handler = contract is null ? trigger : candidates.FirstOrDefault(contract.IsAssignableFrom) ?? trigger;
        var descriptor = For(kind, trigger.Name, message, handler);

        // Work that no request caused is authorized by where it comes from: only the platform runtime starts it.
        return descriptor with
        {
            Policy = descriptor.Policy ?? new SystemAttribute(),
        };
    }

    /// <summary>
    /// A module's name is the second segment of its assembly names in lower case:
    /// <c>Frappe.Orders.Application</c> belongs to <c>orders</c>. Platform assemblies belong to no module.
    /// </summary>
    public static string? ModuleOf(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var segments = (assembly.GetName().Name ?? string.Empty).Split('.');
        return segments is ["Frappe", var module, _, ..] && !string.Equals(module, "Platform", StringComparison.Ordinal)
            ? string.Concat(module.Select(char.ToLowerInvariant))
            : null;
    }
}
