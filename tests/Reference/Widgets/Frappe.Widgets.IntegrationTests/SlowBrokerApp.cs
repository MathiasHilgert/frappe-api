using Frappe.Platform.Messaging.Nats;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A broker of its own, for the tests that make it slow: they would hold back the messages of any other.</summary>
public sealed class SlowBrokerApp : WidgetsApp
{
    protected override void ConfigureMessaging(MessagingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        base.ConfigureMessaging(options);
        options.Lease = TimeSpan.FromSeconds(10);
    }
}
