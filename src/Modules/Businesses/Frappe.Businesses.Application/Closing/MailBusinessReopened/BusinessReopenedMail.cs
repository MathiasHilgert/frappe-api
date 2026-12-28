using Frappe.Businesses.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Closing.MailBusinessReopened;

/// <summary>The mail that says that a business is open again. Its texts are in the files next to it.</summary>
internal static class BusinessReopenedMail
{
    public static Notification Write(OwnerMail mail, bool isBySupport, Uri page)
    {
        var texts = Texts.Of(BusinessReopenedTexts.ResourceManager, mail.Locale);
        var whoever = Unlinked.Of(PersonName.Of(mail.About));
        var title = texts.Get(nameof(BusinessReopenedTexts.Title), Unlinked.Of(mail.Business.Name));
        var body = (isBySupport, mail.To.Id == mail.About.Id) switch
        {
            (true, _) => texts.Get(nameof(BusinessReopenedTexts.BodyOfSupport)),
            (_, true) => texts.Get(nameof(BusinessReopenedTexts.BodyOfWhoeverDid)),
            _ => texts.Get(nameof(BusinessReopenedTexts.Body), whoever),
        };
        return new BusinessMail(mail.Business, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(BusinessReopenedTexts.Button)), page),
        }.To(mail.To.Email);
    }
}
