using Frappe.Branches.Application.Mails;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Branches.Application.Branches.MailBranchEnded;

/// <summary>
/// The mail that says that a branch is closed for good since its last day ended. It names nobody: its texts are in the
/// files next to it.
/// </summary>
internal static class BranchEndedMail
{
    public static Notification Write(MailedBranch mail, DateOnly lastDay, Uri page)
    {
        var texts = Texts.Of(BranchEndedTexts.ResourceManager, mail.Locale);
        return new BranchMail(
            mail,
            texts.Locale,
            texts.Get(nameof(BranchEndedTexts.Title), mail.Name),
            texts.Get(nameof(BranchEndedTexts.Body), Unlinked.Of(mail.BusinessName), lastDay)
        )
        {
            Button = new(texts.Get(nameof(BranchEndedTexts.Button)), page),
            Footer = texts.Get(nameof(BranchEndedTexts.Footer)),
        }.To(mail.To.Email);
    }
}
