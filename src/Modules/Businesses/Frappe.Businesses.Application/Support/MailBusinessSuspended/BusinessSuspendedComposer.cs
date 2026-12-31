using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.MailBusinessSuspended;

/// <summary>Writes to each owner. One that is not suspended any more by then is not told as stopped.</summary>
internal sealed class BusinessSuspendedComposer(OwnerMails mails, IConsoleLinks console)
    : INotificationComposer<BusinessSuspendedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        BusinessSuspendedNotification notification,
        CancellationToken cancellationToken
    )
    {
        PersonId reader = new(notification.PersonId);
        var found = await mails.ToOwnerAsync(reader, reader, cancellationToken);
        if (found.IsFailure)
            return found.Error;

        return found.Value is { } mail && mail.Business.Life.State is BusinessState.Suspended
            ? BusinessSuspendedMail.Write(mail, notification.Reason, console.WriteToSupport)
            : Result.Of<Notification?>(null);
    }
}
