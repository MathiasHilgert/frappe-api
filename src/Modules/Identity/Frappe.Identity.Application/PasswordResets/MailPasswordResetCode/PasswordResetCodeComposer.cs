using Frappe.Identity.Application.Ports;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.MailPasswordResetCode;

/// <summary>
/// An address with no account gets no mail, and a reset that was used already sends no code that would be refused.
/// Whoever asked is not told.
/// </summary>
internal sealed class PasswordResetCodeComposer(
    IPasswordResetRepository resets,
    ISubjectRepository subjects,
    ICodes codes,
    ICodeFailures failures,
    IConsoleLinks console,
    TimeProvider time
) : INotificationComposer<PasswordResetCodeNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        PasswordResetCodeNotification notification,
        CancellationToken cancellationToken
    )
    {
        var reset = await resets.GetAsync(new(notification.PasswordResetId), cancellationToken);
        if (reset is not { Email: { } email, ClosedAt: null } || !reset.Code.IsGood(time.GetUtcNow()))
            return Result.Of<Notification?>(null);

        if (await subjects.FindByEmailAsync(email, cancellationToken) is not { Account: { } account })
            return Result.Of<Notification?>(null);

        // The address may have run out of tries while the mail waited: whoever typed the code would be told to wait.
        if (await failures.WaitAsync(email, cancellationToken) is not null)
            return Result.Of<Notification?>(null);

        var code = codes.Of(reset.Id, reset.Code.Number);
        return PasswordResetMail.Write(email, code, account.Locale, console.ChoosePassword(reset.Id, code));
    }
}
