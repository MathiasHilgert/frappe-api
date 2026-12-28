using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Support.MailBusinessSuspended;

/// <summary>The mail that says that support stopped a business. Its texts are in the files next to it, and so is each reason.</summary>
internal static class BusinessSuspendedMail
{
    public static Notification Write(OwnerMail mail, SuspensionReason reason, Uri support)
    {
        var texts = Texts.Of(BusinessSuspendedTexts.ResourceManager, mail.Locale);
        var why = texts.Get(
            reason switch
            {
                SuspensionReason.Identity => nameof(BusinessSuspendedTexts.ReasonIdentity),
                SuspensionReason.Misuse => nameof(BusinessSuspendedTexts.ReasonMisuse),
                SuspensionReason.Security => nameof(BusinessSuspendedTexts.ReasonSecurity),
                _ => nameof(BusinessSuspendedTexts.ReasonReview),
            }
        );
        return new BusinessMail(
            mail.Business,
            texts.Locale,
            texts.Get(nameof(BusinessSuspendedTexts.Title), Unlinked.Of(mail.Business.Name)),
            texts.Get(nameof(BusinessSuspendedTexts.Body), why)
        )
        {
            Button = new(texts.Get(nameof(BusinessSuspendedTexts.Button)), support),
            Footer = texts.Get(nameof(BusinessSuspendedTexts.Footer)),
        }.To(mail.To.Email);
    }
}
