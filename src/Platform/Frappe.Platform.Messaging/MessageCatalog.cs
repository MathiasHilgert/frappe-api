using System.Collections.Concurrent;
using System.Reflection;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Messaging.Sagas;
using Frappe.Platform.Modules;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Messaging;

/// <summary>
/// Every publisher and subscriber of the modules loaded into the host, found by scanning their assemblies. Built
/// once at startup; a wiring mistake fails here, not when the first message arrives.
/// </summary>
public sealed class MessageCatalog
{
    private readonly ConcurrentDictionary<Type, MessageDescriptor> _messages = new();
    private readonly ILookup<Type, PublisherDescriptor> _publishers;
    private readonly HashSet<string> _globalSubjects;

    public MessageCatalog(IEnumerable<ModuleDescriptor> modules, IEnumerable<ISubscriberSource>? sources = null)
        : this(Scan(modules), sources) { }

    /// <summary>Builds the catalog from an explicit list of types and the module each belongs to.</summary>
    internal MessageCatalog(
        IReadOnlyList<(string Name, Type Type)> scanned,
        IEnumerable<ISubscriberSource>? sources = null
    )
    {
        Modules = [.. scanned.Select(type => type.Name).Distinct(StringComparer.Ordinal)];
        List<(string Name, Type Type)> types = [.. scanned];

        _publishers = types
            .SelectMany(found =>
                Closed(found.Type, typeof(IPublisher<,>))
                    .Select(contract => Publisher(found.Name, found.Type, contract))
            )
            .ToLookup(publisher => publisher.DomainEvent);
        Subscribers =
        [
            .. types.SelectMany(found =>
                Closed(found.Type, typeof(ISubscriber<>))
                    .Select(contract => Subscriber(found.Name, found.Type, contract, types))
            ),
            .. types
                .Where(found => SagaScanner.IsSaga(found.Type))
                .SelectMany(found => SagaScanner.Subscribers(found.Name, found.Type, Describe)),
            .. (sources ?? []).SelectMany(source => source.Subscribers),
        ];

        // A module-private message can be sent with no publisher; whoever handles it is in its own module.
        _globalSubjects = new(
            Publishers
                .Select(publisher => publisher.Message)
                .Concat(
                    Subscribers
                        .Select(subscriber => subscriber.Message)
                        .Where(message => message.Kind == MessageKind.Internal)
                )
                .Where(message => message.IsGlobal)
                .Select(message => message.Subject),
            StringComparer.Ordinal
        );
        Validate();
    }

    /// <summary>The names of the modules loaded into the host.</summary>
    public IReadOnlyList<string> Modules { get; }

    /// <summary>Every consumer: the modules' subscribers, one per message a saga handles, and the platform's own.</summary>
    public IReadOnlyList<SubscriberDescriptor> Subscribers { get; }

    public IEnumerable<PublisherDescriptor> Publishers => _publishers.SelectMany(group => group);

    /// <summary>The durable consumer name of a subscriber. NATS allows no dots in it.</summary>
    public static string ConsumerName(string module, Type subscriber)
    {
        ArgumentNullException.ThrowIfNull(subscriber);
        return $"{module}-{subscriber.Name}";
    }

    /// <summary>Whether the subject is one of the global events or global module-private messages of the loaded modules.</summary>
    public bool IsGlobal(string subject) => _globalSubjects.Contains(subject);

    public MessageDescriptor Describe(Type message) => _messages.GetOrAdd(message, MessageDescriptor.Of);

    /// <summary>The publishers declared for a domain event; most domain events have none and never leave their module.</summary>
    public IEnumerable<PublisherDescriptor> PublishersOf(Type domainEvent) => _publishers[domainEvent];

    private static List<(string Name, Type Type)> Scan(IEnumerable<ModuleDescriptor> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        return
        [
            .. modules
                .SelectMany(module =>
                    module
                        .Assemblies.SelectMany(assembly => assembly.GetTypes())
                        .Select(type => (module.Name, Type: type))
                )
                .Where(found => found.Type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }),
        ];
    }

    private static IEnumerable<Type> Closed(Type type, Type contract) =>
        type.GetInterfaces()
            .Where(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == contract);

    private static HashSet<string> Codes(IEnumerable<string> codes) => new(codes, StringComparer.Ordinal);

    private PublisherDescriptor Publisher(string module, Type publisher, Type contract)
    {
        var arguments = contract.GetGenericArguments();
        var message = Describe(arguments[1]);

        // A command is addressed to another module and is sent, never published; an event or a module-private
        // message is published only by the module that owns it.
        if (message.Kind == MessageKind.Command)
            throw new InvalidOperationException(
                $"{publisher.FullName} must map to an integration event or a module-private message, not to the command {arguments[1].Name}."
            );

        if (!string.Equals(message.Module, module, StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"{publisher.FullName} publishes {arguments[1].Name}, which belongs to the module '{message.Module}', from the module '{module}'."
            );

        return new PublisherDescriptor(publisher, arguments[0], message);
    }

    private SubscriberDescriptor Subscriber(
        string module,
        Type subscriber,
        Type contract,
        List<(string Name, Type Type)> types
    )
    {
        var consumer = ConsumerName(module, subscriber);
        return new SubscriberDescriptor
        {
            Subscriber = subscriber,
            Message = Describe(contract.GetGenericArguments()[0]),
            Module = module,
            Consumer = consumer,
            Trigger = TriggerDescriptor.Dispatching(
                TriggerKind.Subscriber,
                subscriber,
                types.Select(found => found.Type)
            ) with
            {
                Module = module,
                Consumer = consumer,
                AlreadyHandledCodes = Codes(
                    subscriber.GetCustomAttributes<AlreadyHandledAttribute>().Select(attribute => attribute.Code)
                ),
            },
            RetryCodes = Codes(subscriber.GetCustomAttributes<RetryOnAttribute>().Select(attribute => attribute.Code)),
            LatestStateOnly = subscriber.IsDefined(typeof(LatestStateOnlyAttribute), inherit: false),
            AtOnce = subscriber.GetCustomAttribute<AtOnceAttribute>()?.Most,
        };
    }

    private void Validate()
    {
        var duplicated = Subscribers
            .GroupBy(subscriber => subscriber.Consumer, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicated is not null)
            throw new InvalidOperationException($"Two subscribers share the consumer name '{duplicated.Key}'.");

        foreach (var subscriber in Subscribers)
        {
            if (subscriber.AtOnce < 1)
                throw new InvalidOperationException(
                    $"{subscriber.Subscriber.FullName} handles {subscriber.AtOnce} messages at once, so it would handle none."
                );

            var message = subscriber.Message;
            if (
                message.Kind != MessageKind.Event
                && !string.Equals(message.Module, subscriber.Module, StringComparison.Ordinal)
            )
            {
                throw new InvalidOperationException(
                    $"{subscriber.Subscriber.FullName} consumes {message.ClrType.Name}, which belongs to the module '{message.Module}'. "
                        + "A command or a module-private message is consumed only by the module that declares it."
                );
            }
        }

        var twice = Subscribers
            .Where(subscriber => subscriber.Message.Kind == MessageKind.Command)
            .GroupBy(subscriber => subscriber.Message.ClrType)
            .FirstOrDefault(group => group.Count() > 1);
        if (twice is not null)
            throw new InvalidOperationException(
                $"The command {twice.Key.Name} has more than one consumer; it must have exactly one."
            );

        ValidateSagas();
    }

    /// <summary>
    /// A process decides alone what a message means for it, so a module that handles an event in a saga does not
    /// react to it elsewhere as well. A timeout belongs to the saga that requests it.
    /// </summary>
    private void ValidateSagas()
    {
        var global = Subscribers.FirstOrDefault(subscriber =>
            subscriber.Trigger.Kind == TriggerKind.Saga && subscriber.Message.IsGlobal
        );
        if (global is not null)
            throw new InvalidOperationException(
                $"{global.Subscriber.Name} handles the global message {global.Message.ClrType.Name}: a saga keeps its state inside a tenant."
            );

        var shared = Subscribers
            .GroupBy(subscriber => (subscriber.Module, subscriber.Message.ClrType))
            .Where(group => group.Any(subscriber => subscriber.Trigger.Kind == TriggerKind.Saga))
            .FirstOrDefault(group =>
                group.Count() > 1
                && (
                    group.Key.ClrType.IsAssignableTo(typeof(IInternalMessage))
                    || group.Any(subscriber => subscriber.Trigger.Kind != TriggerKind.Saga)
                )
            );
        if (shared is not null)
            throw new InvalidOperationException(
                $"{shared.Key.ClrType.Name} is handled by a saga of the module '{shared.Key.Module}' and by another consumer of it."
            );
    }
}
