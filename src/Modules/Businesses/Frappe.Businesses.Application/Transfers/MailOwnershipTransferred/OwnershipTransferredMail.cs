using Frappe.Businesses.Application.Mails;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferred;

/// <summary>The mail to whoever hands a business over and to whoever takes it. Its texts are in the files next to it.</summary>
internal static class OwnershipTransferredMail
{
    public static Notification Write(
        string to,
        IdentityPerson from,
        IdentityPerson primary,
        MailedBusiness business,
        Locale locale,
        Uri page,
        string support
    )
    {
        var texts = Texts.Of(OwnershipTransferredTexts.ResourceManager, locale);
        var title = texts.Get(
            nameof(OwnershipTransferredTexts.Title),
            Unlinked.Of(business.Name),
            Unlinked.Of(PersonName.Of(primary))
        );
        var body = texts.Get(nameof(OwnershipTransferredTexts.Body), Unlinked.Of(PersonName.Of(from)));
        return new BusinessMail(business, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(OwnershipTransferredTexts.Button)), page),
            Footer = texts.Get(nameof(OwnershipTransferredTexts.Footer), support),
        }.To(to);
    }
}
