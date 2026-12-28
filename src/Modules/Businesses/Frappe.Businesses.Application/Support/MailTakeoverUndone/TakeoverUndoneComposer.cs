using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.MailTakeoverUndone;

internal sealed class TakeoverUndoneComposer(OwnerMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<TakeoverUndoneNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        TakeoverUndoneNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.ToAsync(new(notification.PersonId), new(notification.OwnerId), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        if (found.Value is not { } mail)
            return Result.Of<Notification?>(null);

        var owners = console.Owners(caller.Business());
        return Result.Of(TakeoverUndoneMail.Write(mail, notification.Reader, owners, console.Support));
    }
}
