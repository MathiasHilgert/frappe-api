using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Closing.MailBusinessReopened;

/// <summary>Writes to each owner. One that was closed again by then is not told as open.</summary>
internal sealed class BusinessReopenedComposer(OwnerMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<BusinessReopenedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        BusinessReopenedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.AboutPrimaryOwnerAsync(new(notification.PersonId), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        return found.Value is { } mail && !mail.Business.Life.IsClosing
            ? BusinessReopenedMail.Write(mail, console.Business(caller.Business()))
            : Result.Of<Notification?>(null);
    }
}
