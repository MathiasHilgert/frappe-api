using Frappe.Identity.Application.Ports;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.MailEmailChangeCode;

/// <summary>
/// An address that another account has gets no mail, and whoever asked is not told. Nor does a change that is gone, or
/// whose code would be refused: its mail may have waited for a while.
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
        if (change is not { NewEmail: { } email, ConfirmedAt: null } || !change.Code.IsGood(time.GetUtcNow()))
            return Result.Of<Notification?>(null);

        if (await subjects.FindByEmailAsync(email, cancellationToken) is not null)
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
