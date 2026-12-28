using Frappe.Platform.Messaging.Nats;

namespace Frappe.Media.IntegrationTests.Pictures;

/// <summary>What fails is tried again much later, as in production, and few messages are handled at once.</summary>
public sealed class PatientApp : MediaApp
{
    internal const int AtOnce = 4;

    protected override void ConfigureMessaging(MessagingOptions options)
    {
        base.ConfigureMessaging(options);
        options.Concurrency = AtOnce;
        options.RetrySchedule = [.. Enumerable.Repeat(TimeSpan.FromMinutes(10), 5)];
    }
}
