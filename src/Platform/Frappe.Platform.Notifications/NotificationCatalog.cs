using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Messaging;
using Frappe.Platform.Modules;
using Frappe.Platform.Notifications.Internal;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Notifications;

/// <summary>
/// Every notification of the modules loaded into the host. The platform is their subscriber, so a module only
/// declares and composes them; one that nobody composes fails the start.
/// </summary>
public sealed class NotificationCatalog : ISubscriberSource
{
    public NotificationCatalog(IEnumerable<ModuleDescriptor> modules)
        : this([.. modules.SelectMany(module => module.Assemblies.SelectMany(assembly => assembly.GetTypes()))]) { }

    /// <summary>Builds the catalog from an explicit list of types.</summary>
    internal NotificationCatalog(IReadOnlyList<Type> types)
    {
        var composed = types
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .SelectMany(type => type.GetInterfaces())
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(INotificationComposer<>))
            .Select(type => type.GetGenericArguments()[0])
            .ToLookup(type => type);
        Subscribers =
        [
            .. types
                .Where(type =>
                    type is { IsClass: true, IsAbstract: false } && typeof(INotification).IsAssignableFrom(type)
                )
                .Select(type => Subscriber(type, composed[type].Count())),
        ];
    }

    public IEnumerable<SubscriberDescriptor> Subscribers { get; }

    private static SubscriberDescriptor Subscriber(Type notification, int composers)
    {
        if (composers != 1)
            throw new InvalidOperationException(
                $"{notification.FullName} must have exactly one INotificationComposer, and has {composers}."
            );

        var message = MessageDescriptor.Of(notification);
        var subscriber = typeof(NotificationSubscriber<>).MakeGenericType(message.ClrType);
        var consumer = $"{message.Module}-Notify{message.ClrType.Name}";
        return new SubscriberDescriptor
        {
            Subscriber = subscriber,
            Message = message,
            Module = message.Module,
            Consumer = consumer,
            Trigger = TriggerDescriptor.Dispatching(TriggerKind.Subscriber, subscriber, []) with
            {
                Name = $"Notify{message.ClrType.Name}",
                Module = message.Module,
                Consumer = consumer,
            },
            RetryCodes = new HashSet<string>(StringComparer.Ordinal),
            FinalCodes = new HashSet<string>(StringComparer.Ordinal)
            {
                NotificationErrors.RejectedCode,
                NotificationErrors.NoChannelCode,
            },
            LatestStateOnly = false,
        };
    }
}
