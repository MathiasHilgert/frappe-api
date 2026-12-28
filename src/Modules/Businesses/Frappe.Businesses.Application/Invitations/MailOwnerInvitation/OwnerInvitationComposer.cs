using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.MailOwnerInvitation;

/// <summary>
/// Writes to whoever was invited, in the language of their account when they have one. Whoever invited them is told nothing of
/// that. An invitation that is over, or that was sent again since, sends no link that would be refused.
/// </summary>
internal sealed class OwnerInvitationComposer(
    IInvitationReader invitations,
    IMailedBusinesses businesses,
    IInvitationLinks links,
    IConsoleLinks console,
    IIdentityFacade identity,
    TimeProvider time
) : INotificationComposer<OwnerInvitationNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        OwnerInvitationNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await invitations.FindAsync(new(notification.InvitationId), cancellationToken);
        if (found is null || !found.IsGoodFor(notification.Number, time.GetUtcNow()))
            return Result.Of<Notification?>(null);

        var invitation = found.Invitation;
        var inviter = await identity.ListPeopleAsync([invitation.InvitedBy.Value], cancellationToken);
        if (inviter.IsFailure)
            return inviter.Error;

        if (inviter.Value is not [var invitedBy])
            return Result.Of<Notification?>(null);

        var language = await identity.FindLanguageAsync(invitation.Email.Value, cancellationToken);
        if (language.IsFailure)
            return language.Error;

        if (await businesses.FindAsync(found.BusinessId, cancellationToken) is not { } business)
            return Result.Of<Notification?>(null);

        return OwnerInvitationMail.Write(
            invitation.Email.Value,
            invitedBy,
            business,
            invitation.ExpiresAt,
            OwnerMails.LanguageOf(language.Value, found.Language),
            console.Invitation(links.TokenOf(new(invitation.Id, invitation.Number)))
        );
    }
}
