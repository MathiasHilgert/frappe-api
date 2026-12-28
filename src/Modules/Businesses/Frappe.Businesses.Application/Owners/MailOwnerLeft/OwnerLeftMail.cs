using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Owners.MailOwnerLeft;

/// <summary>The mail that tells the primary owner that another one left. Its texts are in the files next to it.</summary>
internal static class OwnerLeftMail
{
    public static Notification Write(OwnerMail mail, Uri page)
    {
        var texts = Texts.Of(OwnerLeftTexts.ResourceManager, mail.Locale);
        var (owner, business) = (PersonName.Of(mail.About), mail.Business.Name);
        var title = texts.Get(nameof(OwnerLeftTexts.Title), Unlinked.Of(owner), Unlinked.Of(business));

        // One may leave a business that is closed, and nobody is invited to it.
        var isOpen = mail.Business.Life.State is BusinessState.Open;
        var body = texts.Get(isOpen ? nameof(OwnerLeftTexts.Body) : nameof(OwnerLeftTexts.BodyWhenNotOpen));
        return new BusinessMail(mail.Business, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(OwnerLeftTexts.Button)), page),
        }.To(mail.To.Email);
    }
}
