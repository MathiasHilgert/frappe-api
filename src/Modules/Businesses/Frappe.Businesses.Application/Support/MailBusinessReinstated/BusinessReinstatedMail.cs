using Frappe.Businesses.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Support.MailBusinessReinstated;

/// <summary>The mail that says that a business is not suspended any more. Its texts are in the files next to it.</summary>
internal static class BusinessReinstatedMail
{
    public static Notification Write(OwnerMail mail, Uri page)
    {
        var texts = Texts.Of(BusinessReinstatedTexts.ResourceManager, mail.Locale);
        var body = mail.Business.Life.ClosesOn is { } closesOn
            ? texts.Get(nameof(BusinessReinstatedTexts.BodyOfClosed), LastSafeDay.Of(closesOn))
            : texts.Get(nameof(BusinessReinstatedTexts.Body));
        return new BusinessMail(
            mail.Business,
            texts.Locale,
            texts.Get(nameof(BusinessReinstatedTexts.Title), Unlinked.Of(mail.Business.Name)),
            body
        )
        {
            Button = new(texts.Get(nameof(BusinessReinstatedTexts.Button)), page),
        }.To(mail.To.Email);
    }
}
