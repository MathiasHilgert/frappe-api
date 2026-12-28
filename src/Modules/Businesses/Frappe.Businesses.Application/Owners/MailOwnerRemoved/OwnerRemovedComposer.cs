using Frappe.Businesses.Application.Mails;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Owners.MailOwnerRemoved;

/// <summary>Writes to whoever was taken out, who is not an owner by then.</summary>
internal sealed class OwnerRemovedComposer(OwnerMails mails) : INotificationComposer<OwnerRemovedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        OwnerRemovedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.ToAsync(new(notification.PersonId), new(notification.RemovedBy), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        if (found.Value is not { } mail)
            return Result.Of<Notification?>(null);

        return OwnerRemovedMail.Write(mail.To.Email, mail.About, mail.Business.Name, mail.Locale);
    }
}
