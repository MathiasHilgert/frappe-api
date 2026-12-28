using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Invitations.MailInvitationDeclined;

/// <summary>The mail that tells the primary owner that somebody said no. Its texts are in the files next to it.</summary>
internal static class InvitationDeclinedMail
{
    public static Notification Write(string to, StoredInvitation invitation, Locale locale, Uri page)
    {
        var texts = Texts.Of(InvitationDeclinedTexts.ResourceManager, locale);
        var title = texts.Get(nameof(InvitationDeclinedTexts.Title), invitation.Invitation.Email.Value);

        // Closing ends the invitations that were refused too, and nobody is invited to a business that is closed.
        var isOpen = invitation.Life.State is BusinessState.Open;
        var body = texts.Get(
            isOpen ? nameof(InvitationDeclinedTexts.Body) : nameof(InvitationDeclinedTexts.BodyWhenNotOpen),
            Unlinked.Of(invitation.Name)
        );
        return new BusinessMail(texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(InvitationDeclinedTexts.Button)), page),
        }.To(to);
    }
}
