using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferDeclined;

/// <summary>Writes to whoever offered the business. It says that they still have it, so nobody is told once it passed to another.</summary>
internal sealed class OwnershipTransferDeclinedComposer(
    OwnerMails mails,
    IConsoleLinks console,
    ICurrentPrincipal caller
) : INotificationComposer<OwnershipTransferDeclinedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        OwnershipTransferDeclinedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.ToAsync(new(notification.OfferedBy), new(notification.PersonId), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        if (found.Value is not { } mail || mail.Business.PrimaryOwnerId?.Value != notification.OfferedBy)
            return Result.Of<Notification?>(null);

        return OwnershipTransferDeclinedMail.Write(
            mail.To.Email,
            mail.About,
            mail.Business,
            mail.Locale,
            console.Owners(caller.Business())
        );
    }
}
