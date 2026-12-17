using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Notifications.Internal;

/// <summary>
/// Compose, send, record: the provider is called between two short units of work and only the second one records the
/// message as handled. A crash anywhere before it sends again with the same key, the id of the message, which the
/// provider recognises.
/// </summary>
/// <typeparam name="T">The notification.</typeparam>
[ExternalEffect(KeyRetentionHours = KeyRetentionHours)]
internal sealed class NotificationSubscriber<T>(
    IUnitOfWorkScope unitOfWork,
    INotificationComposer<T> composer,
    IEnumerable<INotificationChannel> channels
) : ISubscriber<T>
    where T : class, INotification
{
    /// <summary>How long Resend remembers a key.</summary>
    private const int KeyRetentionHours = 24;

    public async ValueTask<Result> Handle(IncomingMessage<T> incoming, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(incoming);
        var composed = await unitOfWork.RunAsync(
            token => composer.ComposeAsync(incoming.Payload, token),
            writesInbox: false,
            cancellationToken
        );
        if (composed.IsFailure)
            return composed.Error;

        if (composed.Value is { } notification)
        {
            var channel = channels.FirstOrDefault(candidate => candidate.Reaches(notification.To));
            if (channel is null)
                return NotificationErrors.NoChannel;

            var sent = await channel.SendAsync(incoming.Id, notification, cancellationToken);
            if (sent.IsFailure)
                return sent;
        }

        return await unitOfWork.RunAsync(
            _ => ValueTask.FromResult(Result.Success),
            writesInbox: true,
            cancellationToken
        );
    }
}
