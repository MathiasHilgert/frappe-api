using Frappe.Businesses.Application.Mails;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Invitations.MailInvitationAccepted;

/// <summary>The mail that tells the primary owner who came in. Its texts are in the files next to it.</summary>
internal static class InvitationAcceptedMail
{
    public static Notification Write(string to, IdentityPerson owner, MailedBusiness business, Locale locale, Uri page)
    {
        var texts = Texts.Of(InvitationAcceptedTexts.ResourceManager, locale);
        var title = texts.Get(
            nameof(InvitationAcceptedTexts.Title),
            Unlinked.Of(PersonName.Of(owner)),
            Unlinked.Of(business.Name)
        );
        var body = texts.Get(nameof(InvitationAcceptedTexts.Body));
        return new BusinessMail(business, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(InvitationAcceptedTexts.Button)), page),
            Footer = texts.Get(nameof(InvitationAcceptedTexts.Footer)),
        }.To(to);
    }
}
