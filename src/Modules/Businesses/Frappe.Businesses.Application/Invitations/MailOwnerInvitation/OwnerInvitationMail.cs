using Frappe.Businesses.Application.Mails;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Invitations.MailOwnerInvitation;

/// <summary>The mail with the link to an invitation. Its texts are in the files next to it.</summary>
internal static class OwnerInvitationMail
{
    public static Notification Write(
        string to,
        IdentityPerson invitedBy,
        string business,
        DateTimeOffset expiresAt,
        Locale locale,
        Uri page
    )
    {
        var texts = Texts.Of(OwnerInvitationTexts.ResourceManager, locale);
        var title = texts.Get(
            nameof(OwnerInvitationTexts.Title),
            Unlinked.Of(PersonName.Of(invitedBy)),
            Unlinked.Of(business)
        );
        var body = texts.Get(nameof(OwnerInvitationTexts.Body));
        return new BusinessMail(texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(OwnerInvitationTexts.Button)), page),
            Footer = texts.Get(
                nameof(OwnerInvitationTexts.Footer),
                LastSafeDay.Of(expiresAt),
                Unlinked.Of(invitedBy.GivenName)
            ),
            About = texts.Get(nameof(OwnerInvitationTexts.About)),
        }.To(to);
    }
}
