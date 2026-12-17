using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Notifications;

namespace Frappe.Widgets.IntegrationTests.Notifications;

[SuppressMessage(
    "Reliability",
    "FRAPPE1006",
    Justification = "A decorator of the port: whoever calls it is still checked."
)]
internal sealed class CrashingChannel(INotificationChannel inner, ChannelCrashes crashes) : INotificationChannel
{
    public bool Reaches(Recipient recipient) => inner.Reaches(recipient);

    public async ValueTask<Result> SendAsync(
        string idempotencyKey,
        Notification notification,
        CancellationToken cancellationToken
    )
    {
        var sent = await inner.SendAsync(idempotencyKey, notification, cancellationToken);
        crashes.AfterAnswer(notification.To);
        return sent;
    }
}
