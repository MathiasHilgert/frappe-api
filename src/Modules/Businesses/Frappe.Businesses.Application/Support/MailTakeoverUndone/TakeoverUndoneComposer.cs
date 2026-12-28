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

        return found.Value is { } mail
            ? TakeoverUndoneMail.Write(mail, notification.IsOut, console.Owners(caller.Business()), console.Support)
            : Result.Of<Notification?>(null);
    }
}
