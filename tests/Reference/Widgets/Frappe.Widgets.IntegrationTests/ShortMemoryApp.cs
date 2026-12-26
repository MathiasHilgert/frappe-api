using Frappe.Platform.Messaging.Nats;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Streams that forget in seconds what they keep for days in production.</summary>
public sealed class ShortMemoryApp : WidgetsApp
{
    public static readonly TimeSpan Retention = TimeSpan.FromSeconds(4);

    protected override void ConfigureMessaging(MessagingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        base.ConfigureMessaging(options);
        options.StreamRetention = Retention;
        options.DeadLetterRetention = Retention;
        options.DuplicateWindow = TimeSpan.FromSeconds(3);
        options.Lease = TimeSpan.FromSeconds(2);
    }
}
