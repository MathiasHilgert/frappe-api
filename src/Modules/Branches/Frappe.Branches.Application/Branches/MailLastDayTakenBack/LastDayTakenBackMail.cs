using Frappe.Branches.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Branches.Application.Branches.MailLastDayTakenBack;

/// <summary>The mail that says that a branch goes on. Its texts are in the files next to it.</summary>
internal static class LastDayTakenBackMail
{
    public static Notification Write(MailedBranch mail, DateOnly lastDay, Uri page)
    {
        var texts = Texts.Of(LastDayTakenBackTexts.ResourceManager, mail.Locale);
        var title = texts.Get(nameof(LastDayTakenBackTexts.Title), mail.Name, lastDay);
        var body = mail.IsTheirs
            ? texts.Get(nameof(LastDayTakenBackTexts.BodyOfTheirs))
            : texts.Get(nameof(LastDayTakenBackTexts.Body), mail.Who);
        return new BranchMail(mail, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(LastDayTakenBackTexts.Button)), page),
            Footer = mail.IsTheirs
                ? texts.Get(nameof(LastDayTakenBackTexts.FooterOfTheirs))
                : texts.Get(nameof(LastDayTakenBackTexts.Footer), mail.Who),
        }.To(mail.To.Email);
    }
}
