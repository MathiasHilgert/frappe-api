using Frappe.Businesses.Application.Mails;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Owners.MailOwnerLeft;

/// <summary>The mail that tells the primary owner that another one left. Its texts are in the files next to it.</summary>
internal static class OwnerLeftMail
{
    public static Notification Write(string to, IdentityPerson owner, string business, Locale locale, Uri page)
    {
        var texts = Texts.Of(OwnerLeftTexts.ResourceManager, locale);
        var title = texts.Get(nameof(OwnerLeftTexts.Title), Unlinked.Of(PersonName.Of(owner)), Unlinked.Of(business));
        var body = texts.Get(nameof(OwnerLeftTexts.Body));
        return new BusinessMail(texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(OwnerLeftTexts.Button)), page),
        }.To(to);
    }
}
