using Frappe.Businesses.Application.Mails;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferOffered;

/// <summary>The mail that offers a business to one of its owners. Its texts are in the files next to it.</summary>
internal static class OwnershipTransferOfferedMail
{
    public static Notification Write(
        string to,
        IdentityPerson offeredBy,
        MailedBusiness business,
        DateTimeOffset expiresAt,
        Locale locale,
        Uri page
    )
    {
        var texts = Texts.Of(OwnershipTransferOfferedTexts.ResourceManager, locale);
        var title = texts.Get(
            nameof(OwnershipTransferOfferedTexts.Title),
            Unlinked.Of(PersonName.Of(offeredBy)),
            Unlinked.Of(business.Name)
        );
        var body = texts.Get(nameof(OwnershipTransferOfferedTexts.Body), Unlinked.Of(offeredBy.GivenName));
        return new BusinessMail(business, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(OwnershipTransferOfferedTexts.Button)), page),
            Footer = texts.Get(nameof(OwnershipTransferOfferedTexts.Footer), LastSafeDay.Of(expiresAt)),
        }.To(to);
    }
}
