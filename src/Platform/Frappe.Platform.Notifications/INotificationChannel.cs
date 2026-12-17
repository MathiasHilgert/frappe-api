using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Notifications;

/// <summary>Carries notifications to one kind of recipient.</summary>
public interface INotificationChannel
{
    bool Reaches(Recipient recipient);

    /// <summary>
    /// Sends once per key: the same key again is the same notification, and is not delivered twice. Returns an error
    /// for what the provider will never accept and throws for anything worth another try.
    /// </summary>
    [SideEffect]
    ValueTask<Result> SendAsync(string idempotencyKey, Notification notification, CancellationToken cancellationToken);
}
