using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.MailInvitationDeclined;

/// <summary>
/// Writes to whoever invited, also when the business passed to somebody else meanwhile. It names the address, which they wrote
/// themselves, and never whose it is. The invitation is kept for a day after it ends, for this.
/// </summary>
internal sealed class InvitationDeclinedComposer(
    IInvitationReader invitations,
    IIdentityFacade identity,
    IConsoleLinks console
) : INotificationComposer<InvitationDeclinedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        InvitationDeclinedNotification notification,
        CancellationToken cancellationToken
    )
    {
        if (await invitations.FindAsync(new(notification.InvitationId), cancellationToken) is not { } found)
            return Result.Of<Notification?>(null);

        var people = await identity.ListPeopleAsync([found.Invitation.InvitedBy.Value], cancellationToken);
        if (people.IsFailure)
            return people.Error;

        if (people.Value is not [var reader])
            return Result.Of<Notification?>(null);

        return InvitationDeclinedMail.Write(
            reader.Email,
            found.Invitation.Email.Value,
            found.Name,
            OwnerMails.LanguageOf(reader.Language, found.Language),
            console.Owners(found.BusinessId)
        );
    }
}
