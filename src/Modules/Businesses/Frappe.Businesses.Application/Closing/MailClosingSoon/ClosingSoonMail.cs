using Frappe.Businesses.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Closing.MailClosingSoon;

/// <summary>The mail that says that a business is about to be closed for good. Its texts are in the files next to it.</summary>
internal static class ClosingSoonMail
{
    public static Notification Write(OwnerMail mail, Uri page, string support)
    {
        var texts = Texts.Of(ClosingSoonTexts.ResourceManager, mail.Locale);
        var lastDay = LastSafeDay.Of(mail.Business.Life.ClosesOn!.Value);
        var primary = Unlinked.Of(PersonName.Of(mail.About));
        var isTheirs = mail.To.Id == mail.About.Id;
        var isSuspended = mail.Business.Life.SuspendedAt is not null;
        var title = texts.Get(nameof(ClosingSoonTexts.Title), Unlinked.Of(mail.Business.Name), lastDay);
        var body = isTheirs
            ? texts.Get(nameof(ClosingSoonTexts.BodyOfPrimary))
            : texts.Get(nameof(ClosingSoonTexts.Body), primary);
        return new BusinessMail(mail.Business, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(ClosingSoonTexts.Button)), page),
            Footer = texts.Get(
                isSuspended ? nameof(ClosingSoonTexts.FooterOfSuspended) : nameof(ClosingSoonTexts.Footer),
                support
            ),
        }.To(mail.To.Email);
    }
}
