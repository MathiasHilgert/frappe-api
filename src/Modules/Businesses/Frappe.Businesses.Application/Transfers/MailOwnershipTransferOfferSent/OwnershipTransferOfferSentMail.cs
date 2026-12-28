using Frappe.Businesses.Application.Mails;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferOfferSent;

/// <summary>The mail that tells somebody that they offered their business. Its texts are in the files next to it.</summary>
internal static class OwnershipTransferOfferSentMail
{
    public static Notification Write(
        string to,
        IdentityPerson offeredTo,
        MailedBusiness business,
        Locale locale,
        Uri page
    )
    {
        var texts = Texts.Of(OwnershipTransferOfferSentTexts.ResourceManager, locale);
        var title = texts.Get(
            nameof(OwnershipTransferOfferSentTexts.Title),
            Unlinked.Of(business.Name),
            Unlinked.Of(PersonName.Of(offeredTo))
        );
        var body = texts.Get(nameof(OwnershipTransferOfferSentTexts.Body), Unlinked.Of(offeredTo.GivenName));
        return new BusinessMail(business, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(OwnershipTransferOfferSentTexts.Button)), page),
            Footer = texts.Get(nameof(OwnershipTransferOfferSentTexts.Footer)),
        }.To(to);
    }
}
