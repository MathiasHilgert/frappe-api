using Frappe.Platform.Dependencies;
using Frappe.Platform.Messaging.Nats.Internal;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Messaging.Nats;

public static class NatsMessagingServiceCollectionExtensions
{
    /// <summary>
    /// Registers the messaging runtime: the outbox relay, the webhook relay, one consumer per subscriber and the dead-letter
    /// forwarder. Only the host that runs asynchronous work calls this; a host that merely writes to an outbox
    /// needs no connection to NATS.
    /// </summary>
    public static IServiceCollection AddFrappeMessagingRuntime(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddOptions<NatsOptions>().Bind(configuration.GetSection(NatsOptions.Section)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<NatsOptions>, NatsOptionsValidator>());
        services
            .AddOptions<MessagingOptions>()
            .Bind(configuration.GetSection(MessagingOptions.Section))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<MessagingOptions>, MessagingOptionsValidator>()
        );
        services.AddDependency<NatsHealthCheck>("nats", Criticality.Critical);

        services.AddFrappeMessaging();
        services.TryAddSingleton(KeptTime.Instance);
        services.TryAddSingleton<IRuntimeFaults, NoFaults>();
        services.TryAddSingleton<NatsSession>();
        services.TryAddSingleton<Topology>();
        services.TryAddSingleton<MessageProcessor>();
        services.AddHostedService<OutboxRelay>();
        services.AddHostedService<WebhookRelay>();
        services.AddHostedService<SubscriberHost>();
        services.AddHostedService<DeadLetterForwarder>();
        services.AddHostedService<BacklogMonitor>();
        return services;
    }
}
