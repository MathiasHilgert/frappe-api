using Frappe.Businesses.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Invitations.MailInvitationDeclined;

/// <summary>The mail that tells the primary owner that somebody said no. Its texts are in the files next to it.</summary>
internal static class InvitationDeclinedMail
{
    public static Notification Write(string to, string invited, string business, Locale locale, Uri page)
    {
        var texts = Texts.Of(InvitationDeclinedTexts.ResourceManager, locale);
        var title = texts.Get(nameof(InvitationDeclinedTexts.Title), invited);
        var body = texts.Get(nameof(InvitationDeclinedTexts.Body), Unlinked.Of(business));
        return new BusinessMail(texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(InvitationDeclinedTexts.Button)), page),
        }.To(to);
    }
}
