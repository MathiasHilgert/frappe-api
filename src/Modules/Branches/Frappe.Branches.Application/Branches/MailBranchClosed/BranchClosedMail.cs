using Frappe.Branches.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Branches.Application.Branches.MailBranchClosed;

/// <summary>
/// The mail that says that a branch was closed for good, or the last day it serves. Its texts are in the files next to it. It never
/// says why: the reason is for whoever closed it.
/// </summary>
internal static class BranchClosedMail
{
    public static Notification Write(MailedBranch mail, DateOnly? lastDay, Uri page)
    {
        var texts = Texts.Of(BranchClosedTexts.ResourceManager, mail.Locale);
        var business = Unlinked.Of(mail.BusinessName);
        var isGoing = lastDay is not null;
        var title = lastDay is { } day
            ? texts.Get(nameof(BranchClosedTexts.TitleOfLastDay), mail.Name, day)
            : texts.Get(nameof(BranchClosedTexts.Title), mail.Name);
        var body = (isGoing, mail.IsTheirs) switch
        {
            (true, true) => texts.Get(nameof(BranchClosedTexts.BodyOfLastDayOfTheirs)),
            (true, false) => texts.Get(nameof(BranchClosedTexts.BodyOfLastDay), mail.Who),
            (false, true) => texts.Get(nameof(BranchClosedTexts.BodyOfTheirs), business),
            _ => texts.Get(nameof(BranchClosedTexts.Body), mail.Who, business),
        };
        var footer = (isGoing, mail.IsTheirs) switch
        {
            (true, true) => texts.Get(nameof(BranchClosedTexts.FooterOfLastDayOfTheirs)),
            (true, false) => texts.Get(nameof(BranchClosedTexts.FooterOfLastDay), mail.Who),
            (false, true) => texts.Get(nameof(BranchClosedTexts.FooterOfTheirs)),
            _ => texts.Get(nameof(BranchClosedTexts.Footer), mail.Who),
        };
        return new BranchMail(mail, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(BranchClosedTexts.Button)), page),
            Footer = footer,
        }.To(mail.To.Email);
    }
}
