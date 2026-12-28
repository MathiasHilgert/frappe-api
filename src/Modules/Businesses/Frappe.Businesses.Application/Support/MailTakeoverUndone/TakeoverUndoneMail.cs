using Frappe.Businesses.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Support.MailTakeoverUndone;

/// <summary>
/// The mail that says that support undid what was done with a stolen account. Only whose it was is told that somebody had it.
/// Its texts are in the files next to it.
/// </summary>
internal static class TakeoverUndoneMail
{
    public static Notification Write(OwnerMail mail, bool isOut, Uri owners, string support)
    {
        var texts = Texts.Of(TakeoverUndoneTexts.ResourceManager, mail.Locale);
        var (business, owner) = (Unlinked.Of(mail.Business.Name), Unlinked.Of(PersonName.Of(mail.About)));
        var button = new BusinessMailButton(texts.Get(nameof(TakeoverUndoneTexts.Button)), owners);
        if (mail.To.Id == mail.About.Id)
        {
            return new BusinessMail(
                mail.Business,
                texts.Locale,
                texts.Get(nameof(TakeoverUndoneTexts.Title), business),
                texts.Get(nameof(TakeoverUndoneTexts.Body))
            )
            {
                Button = button,
                Footer = texts.Get(nameof(TakeoverUndoneTexts.Footer), support),
            }.To(mail.To.Email);
        }

        var title = isOut ? nameof(TakeoverUndoneTexts.TitleOfOut) : nameof(TakeoverUndoneTexts.TitleOfOther);
        var body = isOut ? nameof(TakeoverUndoneTexts.BodyOfOut) : nameof(TakeoverUndoneTexts.BodyOfOther);
        return new BusinessMail(mail.Business, texts.Locale, texts.Get(title, business, owner), texts.Get(body, owner))
        {
            // Whoever is out has no page to look at.
            Button = isOut ? null : button,
            Footer = texts.Get(nameof(TakeoverUndoneTexts.FooterOfOther), support),
        }.To(mail.To.Email);
    }
}
