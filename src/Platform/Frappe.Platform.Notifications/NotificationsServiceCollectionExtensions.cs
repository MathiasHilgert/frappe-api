using Frappe.Platform.Dependencies;
using Frappe.Platform.Messaging;
using Frappe.Platform.Notifications.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Notifications;

public static class NotificationsServiceCollectionExtensions
{
    internal const string EmailClient = "email";

    /// <summary>
    /// Registers what sends notifications. Only the Worker does: every other host just writes them to an outbox.
    /// </summary>
    public static IServiceCollection AddFrappeNotifications(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.Section)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>());
        services.AddHttpClient(EmailClient, (provider, client) =>
            client.BaseAddress = provider.GetRequiredService<IOptions<EmailOptions>>().Value.BaseAddress
        );
        services.AddTransient(Email);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISubscriberSource, NotificationCatalog>());
        services.AddDependency<EmailHealthCheck>("email", Criticality.Degradable, typeof(INotificationChannel));
        return services;
    }

    private static INotificationChannel Email(IServiceProvider provider)
    {
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(EmailClient);
        var options = provider.GetRequiredService<IOptions<EmailOptions>>();
        return options.Value.Provider switch
        {
            EmailProvider.Resend => new ResendChannel(client, options),
            _ => new MailpitChannel(client, options),
        };
    }
}
