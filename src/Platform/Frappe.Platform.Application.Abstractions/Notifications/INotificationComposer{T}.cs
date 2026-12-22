using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>
/// Writes a notification when it is about to be sent, in the language of whoever caused it; a global one carries no
/// language, and its composer takes it from the row it is about. It runs in its own unit of work and can run again for
/// the same notification, so it only reads.
/// </summary>
/// <typeparam name="T">The notification. Each one has exactly one composer, in its module.</typeparam>
public interface INotificationComposer<in T>
    where T : INotification
{
    /// <summary>
    /// Returns what to send and to whom, <see langword="null"/> when there is no longer anybody to tell, or an
    /// error, which dead-letters the notification.
    /// </summary>
    ValueTask<Result<Notification?>> ComposeAsync(T notification, CancellationToken cancellationToken);
}
