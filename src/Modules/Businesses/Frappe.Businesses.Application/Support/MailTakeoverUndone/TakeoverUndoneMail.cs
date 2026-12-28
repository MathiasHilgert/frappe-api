using Frappe.Businesses.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Support.MailTakeoverUndone;

/// <summary>
/// The mail that says that support undid what was done with a stolen account. Only whose it was is told that somebody had it.
/// The business is theirs again, or of somebody they passed it on to since, and each one reads which. Its texts are in the
/// files next to it.
/// </summary>
internal static class TakeoverUndoneMail
{
    /// <summary>What each one reads: whoever is out, whose account it was, whoever had the business, and whoever has it.</summary>
    /// <returns>None for somebody who has nothing to be told any more: the business changed hands before the mail left.</returns>
    public static Notification? Write(OwnerMail mail, TakeoverReader reader, Uri owners, string support)
    {
        var primary = mail.Business.PrimaryOwnerId?.Value;
        var words = (reader, IsBack: primary == mail.About.Id) switch
        {
            (TakeoverReader.Out, _) => (
                nameof(TakeoverUndoneTexts.TitleOfOut),
                nameof(TakeoverUndoneTexts.BodyOfOut),
                nameof(TakeoverUndoneTexts.FooterOfOther)
            ),
            (TakeoverReader.Owner, true) => (
                nameof(TakeoverUndoneTexts.Title),
                nameof(TakeoverUndoneTexts.Body),
                nameof(TakeoverUndoneTexts.Footer)
            ),
            (TakeoverReader.Owner, false) when primary is not null => (
                nameof(TakeoverUndoneTexts.TitleOfKept),
                nameof(TakeoverUndoneTexts.BodyOfKept),
                nameof(TakeoverUndoneTexts.Footer)
            ),
            (TakeoverReader.Previous, true) => (
                nameof(TakeoverUndoneTexts.TitleOfOther),
                nameof(TakeoverUndoneTexts.BodyOfOther),
                nameof(TakeoverUndoneTexts.FooterOfOther)
            ),
            (TakeoverReader.Primary, _) when primary == mail.To.Id => (
                nameof(TakeoverUndoneTexts.TitleOfKept),
                nameof(TakeoverUndoneTexts.BodyOfPrimary),
                nameof(TakeoverUndoneTexts.Footer)
            ),
            _ => ((string Title, string Body, string Footer)?)null,
        };
        if (words is not { } said)
            return null;

        var texts = Texts.Of(TakeoverUndoneTexts.ResourceManager, mail.Locale);
        var (business, name) = (Unlinked.Of(mail.Business.Name), Unlinked.Of(PersonName.Of(mail.About)));
        return new BusinessMail(
            mail.Business,
            texts.Locale,
            texts.Get(said.Title, business, name),
            texts.Get(said.Body, name)
        )
        {
            // Whoever is out has no page to look at.
            Button =
                reader is TakeoverReader.Out
                    ? null
                    : new BusinessMailButton(texts.Get(nameof(TakeoverUndoneTexts.Button)), owners),
            Footer = texts.Get(said.Footer, support),
        }.To(mail.To.Email);
    }
}
