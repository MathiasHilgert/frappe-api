using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferOfferSent;

/// <summary>
/// Writes to whoever offered the business. An offer that is over by then is not told: there is nothing left to cancel, and
/// one that was accepted has a mail of its own.
/// </summary>
internal sealed class OwnershipTransferOfferSentComposer(
    OwnerMails mails,
    IConsoleLinks console,
    ICurrentPrincipal caller,
    TimeProvider time
) : INotificationComposer<OwnershipTransferOfferSentNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        OwnershipTransferOfferSentNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.ToAsync(new(notification.OfferedBy), new(notification.PersonId), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        if (found.Value is not { } mail || mail.Business.OfferTo(new(notification.PersonId), time.GetUtcNow()) is null)
            return Result.Of<Notification?>(null);

        return OwnershipTransferOfferSentMail.Write(
            mail.To.Email,
            mail.About,
            mail.Business,
            mail.Locale,
            console.OwnershipTransfer(caller.Business())
        );
    }
}
