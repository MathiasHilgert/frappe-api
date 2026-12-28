using Frappe.Businesses.Application.Mails;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Owners.MailOwnerRemoved;

/// <summary>The mail to whoever stopped being an owner. Its texts are in the files next to it.</summary>
internal static class OwnerRemovedMail
{
    public static Notification Write(string to, IdentityPerson removedBy, MailedBusiness business, Locale locale)
    {
        var texts = Texts.Of(OwnerRemovedTexts.ResourceManager, locale);
        var title = texts.Get(nameof(OwnerRemovedTexts.Title), Unlinked.Of(business.Name));
        var body = texts.Get(nameof(OwnerRemovedTexts.Body), Unlinked.Of(PersonName.Of(removedBy)));
        return new BusinessMail(business, texts.Locale, title, body)
        {
            Footer = texts.Get(nameof(OwnerRemovedTexts.Footer)),
        }.To(to);
    }
}
