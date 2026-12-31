using Frappe.Branches.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Branches.Application.Branches.MailBranchMoved;

/// <summary>
/// The mail that says that a branch moved, and never where to. Its texts are in the files next to it.
/// </summary>
internal static class BranchMovedMail
{
    public static Notification Write(MailedBranch mail, DateTimeOffset movedAt, Uri page, string support)
    {
        var texts = Texts.Of(BranchMovedTexts.ResourceManager, mail.Locale);
        var there = mail.Stored.Schedule.AsTimetable(mail.Stored.HasStops).ThereAt(movedAt);
        var title = texts.Get(nameof(BranchMovedTexts.Title), mail.Name);

        // Nobody goes to an address that is not shown.
        var body = (mail.Stored.Branch.IsAddressPublic, mail.IsTheirs) switch
        {
            (true, true) => texts.Get(nameof(BranchMovedTexts.BodyOfTheirs), there),
            (true, false) => texts.Get(nameof(BranchMovedTexts.Body), mail.Who, there),
            (false, true) => texts.Get(nameof(BranchMovedTexts.BodyOfHiddenOfTheirs), there),
            _ => texts.Get(nameof(BranchMovedTexts.BodyOfHidden), mail.Who, there),
        };
        return new BranchMail(mail, texts.Locale, title, body)
        {
            Button = new(texts.Get(nameof(BranchMovedTexts.Button)), page),
            Footer = texts.Get(nameof(BranchMovedTexts.Footer), support),
        }.To(mail.To.Email);
    }
}
