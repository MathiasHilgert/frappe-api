using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Transfers.MailOwnershipTransferDeclined;

/// <summary>The mail that tells the primary owner that their offer was not accepted. Its texts are in the files next to it.</summary>
internal static class OwnershipTransferDeclinedMail
{
    public static Notification Write(
        string to,
        IdentityPerson declinedBy,
        MailedBusiness business,
        Locale locale,
        Uri page
    )
    {
        var texts = Texts.Of(OwnershipTransferDeclinedTexts.ResourceManager, locale);
        var title = texts.Get(nameof(OwnershipTransferDeclinedTexts.Title), Unlinked.Of(PersonName.Of(declinedBy)));

        // It may have been closed before the mail left, and one that is closed is not offered.
        var isOpen = business.Life.State is BusinessState.Open;
        var body = texts.Get(
            isOpen
                ? nameof(OwnershipTransferDeclinedTexts.Body)
                : nameof(OwnershipTransferDeclinedTexts.BodyWhenNotOpen),
            Unlinked.Of(business.Name)
        );
        return new BusinessMail(business, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(OwnershipTransferDeclinedTexts.Button)), page),
        }.To(to);
    }
}
