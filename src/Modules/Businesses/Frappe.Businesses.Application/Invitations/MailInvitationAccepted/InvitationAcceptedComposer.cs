using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.MailInvitationAccepted;

/// <summary>Writes to whoever is the primary owner when the mail leaves.</summary>
internal sealed class InvitationAcceptedComposer(OwnerMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<InvitationAcceptedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        InvitationAcceptedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.ToPrimaryOwnerAsync(new(notification.PersonId), cancellationToken);
        if (found.IsFailure)
            return found.Error;

        if (found.Value is not { } mail)
            return Result.Of<Notification?>(null);

        return InvitationAcceptedMail.Write(
            mail.To.Email,
            mail.About,
            mail.Business.Name,
            mail.Locale,
            console.Owners(caller.Business())
        );
    }
}
