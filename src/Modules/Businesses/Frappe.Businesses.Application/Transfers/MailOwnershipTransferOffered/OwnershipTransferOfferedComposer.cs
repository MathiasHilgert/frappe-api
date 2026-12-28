using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferOffered;

/// <summary>Writes to whoever the business is offered to. An offer that is over by then is not told.</summary>
internal sealed class OwnershipTransferOfferedComposer(
    OwnerMails mails,
    IConsoleLinks console,
    ICurrentPrincipal caller,
    TimeProvider time
) : INotificationComposer<OwnershipTransferOfferedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        OwnershipTransferOfferedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.ToAsync(new(notification.PersonId), new(notification.OfferedBy), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        if (
            found.Value is not { } mail
            || mail.Business.OfferTo(new(notification.PersonId), time.GetUtcNow()) is not { } offer
        )
            return Result.Of<Notification?>(null);

        return OwnershipTransferOfferedMail.Write(
            mail.To.Email,
            mail.About,
            mail.Business.Name,
            offer.ExpiresAt,
            mail.Locale,
            console.OwnershipTransfer(caller.Business())
        );
    }
}
