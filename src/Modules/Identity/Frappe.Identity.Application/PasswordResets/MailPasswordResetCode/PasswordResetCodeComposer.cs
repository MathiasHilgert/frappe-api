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
        if (reset is not { Email: { } email } || reset.Code.IsExpired(time.GetUtcNow()))
            return Result.Of<Notification?>(null);

        if (await subjects.FindByEmailAsync(email, cancellationToken) is not { Account: { } account } subject)
            return Result.Of<Notification?>(null);

        if (!subject.Takes(reset))
            return Result.Of<Notification?>(null);

        var code = codes.Of(reset.Id, reset.Code.Number);
        return PasswordResetMail.Write(email, code, account.Locale, console.ChoosePassword(reset.Id, code));
    }
}
