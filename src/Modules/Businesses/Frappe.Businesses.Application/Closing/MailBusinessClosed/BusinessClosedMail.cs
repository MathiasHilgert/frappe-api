using Frappe.Businesses.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Closing.MailBusinessClosed;

/// <summary>The mail that says that a business was closed. Its texts are in the files next to it.</summary>
internal static class BusinessClosedMail
{
    public static Notification Write(OwnerMail mail, Uri page, string support)
    {
        var texts = Texts.Of(BusinessClosedTexts.ResourceManager, mail.Locale);
        var lastDay = LastSafeDay.Of(mail.Business.Life.ClosesOn!.Value);
        var primary = Unlinked.Of(PersonName.Of(mail.About));
        var isTheirs = mail.To.Id == mail.About.Id;
        var isSuspended = mail.Business.Life.SuspendedAt is not null;
        var title = texts.Get(nameof(BusinessClosedTexts.Title), Unlinked.Of(mail.Business.Name));
        var body = isTheirs
            ? texts.Get(nameof(BusinessClosedTexts.BodyOfPrimary), lastDay)
            : texts.Get(nameof(BusinessClosedTexts.Body), primary, lastDay);
        return new BusinessMail(mail.Business, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(BusinessClosedTexts.Button)), page),
            Footer = texts.Get(
                isSuspended ? nameof(BusinessClosedTexts.FooterOfSuspended) : nameof(BusinessClosedTexts.Footer),
                support
            ),
        }.To(mail.To.Email);
    }
}
