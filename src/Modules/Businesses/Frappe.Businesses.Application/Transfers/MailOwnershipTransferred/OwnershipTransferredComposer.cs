using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferred;

/// <summary>Writes to one of the two about the other, whoever is the primary owner when the mail leaves.</summary>
internal sealed class OwnershipTransferredComposer(OwnerMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<OwnershipTransferredNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        OwnershipTransferredNotification notification,
        CancellationToken cancellationToken
    )
    {
        var isPrevious = notification.PersonId == notification.PreviousOwnerId;
        var found = await mails.ToAsync(
            new(notification.PersonId),
            new(isPrevious ? notification.PrimaryOwnerId : notification.PreviousOwnerId),
            cancellationToken
        );
        if (found.IsFailure)
            return found.Error;

        if (found.Value is not { } mail)
            return Result.Of<Notification?>(null);

        return OwnershipTransferredMail.Write(
            mail.To.Email,
            isPrevious ? mail.To : mail.About,
            isPrevious ? mail.About : mail.To,
            mail.Business.Name,
            mail.Locale,
            console.Business(caller.Business()),
            console.Support
        );
    }
}
