using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Closing.MailBusinessClosed;

/// <summary>Writes to each owner. One that was opened again by then is not told as closed.</summary>
internal sealed class BusinessClosedComposer(OwnerMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<BusinessClosedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        BusinessClosedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.AboutPrimaryOwnerAsync(new(notification.PersonId), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        return found.Value is { } mail && mail.Business.Life.IsClosing
            ? BusinessClosedMail.Write(mail, console.Business(caller.Business()), console.Support)
            : Result.Of<Notification?>(null);
    }
}
