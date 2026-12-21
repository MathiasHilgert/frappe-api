using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Contracts;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Messaging;

/// <summary>A message type and the contract its attribute declares. Names are written by hand, never derived.</summary>
/// <param name="ClrType">The message type.</param>
/// <param name="Kind">The kind of message.</param>
/// <param name="Module">The module whose stream carries it: the publisher of an event, the receiver of a command.</param>
/// <param name="Subject">The NATS subject, which is also the CloudEvents type.</param>
public sealed partial record MessageDescriptor(Type ClrType, MessageKind Kind, string Module, string Subject)
{
    public const string SubjectPrefix = "frappe";
    public const string InternalSegment = "_internal";

    /// <summary>Where a stream holds the messages of its module that are not due yet.</summary>
    public const string SchedulesSegment = "_schedules";

    /// <summary>Whether the message belongs to no tenant. An integration event or a module-private message declares it.</summary>
    public bool IsGlobal { get; init; }

    /// <summary>The event that says a command expired before it started; only a command that names one has a deadline.</summary>
    public Type? ExpiryEvent { get; } =
        ClrType
            .GetCustomAttributes(inherit: false)
            .Select(attribute => attribute.GetType())
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ExpiresWithAttribute<>))
            .Select(type => type.GetGenericArguments()[0])
            .SingleOrDefault();

    /// <summary>Reads the contract of a message type, or explains why the type declares none.</summary>
    public static MessageDescriptor Of(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.GetCustomAttribute<EventAttribute>() is { } @event && typeof(IIntegrationEvent).IsAssignableFrom(type))
            return Versioned(type, MessageKind.Event, @event.Name) with { IsGlobal = @event.IsGlobal };

        if (
            type.GetCustomAttribute<CommandAttribute>() is { } command
            && typeof(IIntegrationCommand).IsAssignableFrom(type)
        )
            return Versioned(type, MessageKind.Command, command.Name);

        if (
            type.GetCustomAttribute<InternalMessageAttribute>() is { } @internal
            && typeof(IInternalMessage).IsAssignableFrom(type)
        )
        {
            var module = TriggerDescriptor.ModuleOf(type.Assembly)
                ?? throw new InvalidOperationException(
                    $"{type.FullName} is a module-private message declared outside a module."
                );
            RequireName(type, @internal.Name, minimumSegments: 1);
            return new(
                type,
                MessageKind.Internal,
                module,
                $"{SubjectPrefix}.{module}.{InternalSegment}.{@internal.Name}"
            )
            {
                IsGlobal = @internal.IsGlobal,
            };
        }

        throw new InvalidOperationException(
            $"{type.FullName} is not a message: declare an integration event with [Event], an integration command with "
                + "[Command] or a module-private message with [InternalMessage], and implement the matching interface."
        );
    }

    private static MessageDescriptor Versioned(Type type, MessageKind kind, string name)
    {
        RequireName(type, name, minimumSegments: 3);
        var suffix = VersionSuffix().Match(type.Name);
        if (!suffix.Success)
            throw new InvalidOperationException(
                $"{type.FullName} must end with its contract version, as in OrderPlacedV1."
            );

        var version = int.Parse(suffix.Groups["version"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture);
        return new(
            type,
            kind,
            name[..name.IndexOf('.', StringComparison.Ordinal)],
            $"{SubjectPrefix}.{name}.v{version}"
        );
    }

    private static void RequireName(Type type, string name, int minimumSegments)
    {
        if (!NameGrammar().IsMatch(name) || name.Split('.').Length < minimumSegments)
        {
            throw new InvalidOperationException(
                $"{type.FullName} declares the name '{name}': a name is lower-case segments separated by dots, "
                    + $"at least {minimumSegments} of them."
            );
        }
    }

    [GeneratedRegex(
        @"V(?<version>[1-9][0-9]*)\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex VersionSuffix();

    [GeneratedRegex(
        @"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)*\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex NameGrammar();
}
