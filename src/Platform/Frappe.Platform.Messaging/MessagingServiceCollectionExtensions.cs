using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Platform.Messaging;

public static class MessagingServiceCollectionExtensions
{
    /// <summary>Registers the catalog of publishers and subscribers. Every host that writes to an outbox needs it.</summary>
    public static IServiceCollection AddFrappeMessaging(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<MessageCatalog>();
        return services;
    }
}
