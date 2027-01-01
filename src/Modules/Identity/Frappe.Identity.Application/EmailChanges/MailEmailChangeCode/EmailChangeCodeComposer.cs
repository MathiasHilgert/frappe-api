using Frappe.Identity.Application.AccountExists;
using Frappe.Identity.Application.Ports;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.MailEmailChangeCode;

/// <summary>
/// Whoever asks for an address that another account has is told nothing: its owner is, in their own language, and gets no
/// code. A change that is gone, or whose code would be refused, gets no mail: it may have waited for a while.
/// </summary>
internal sealed class EmailChangeCodeComposer(
    IEmailChangeRepository changes,
    ISubjectRepository subjects,
    ICodes codes,
    ICodeFailures failures,
    IConsoleLinks console,
    TimeProvider time
) : INotificationComposer<EmailChangeCodeNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        EmailChangeCodeNotification notification,
        CancellationToken cancellationToken
    )
    {
        var change = await changes.GetAsync(new(notification.EmailChangeId), cancellationToken);
        var now = time.GetUtcNow();
        if (change is not { NewEmail: { } email, ConfirmedAt: null } || change.Code.IsExpired(now))
            return Result.Of<Notification?>(null);

        if (await subjects.FindByEmailAsync(email, cancellationToken) is { Account: { } owner })
            return AccountExistsMail.OfEmailChange(email, owner.Locale, console.SignIn);

        // Somebody spent its tries while the mail waited.
        if (!change.Code.IsGood(now))
            return Result.Of<Notification?>(null);

        if (await subjects.GetAsync(change.SubjectId, cancellationToken) is not { Account: { } account })
            return Result.Of<Notification?>(null);

        // The address may have run out of tries while the mail waited: whoever typed the code would be told to wait.
        if (await failures.WaitAsync(email, cancellationToken) is not null)
            return Result.Of<Notification?>(null);

        var code = codes.Of(change.Id, change.Code.Number);
        return EmailChangeMail.Write(email, code, account.Locale, console.ConfirmEmail(change.Id, code));
    }
}
