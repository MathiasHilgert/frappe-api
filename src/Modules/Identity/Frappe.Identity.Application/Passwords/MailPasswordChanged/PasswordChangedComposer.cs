using Frappe.Identity.Application.Ports;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Passwords.MailPasswordChanged;

internal sealed class PasswordChangedComposer(ISubjectRepository subjects, IConsoleLinks console)
    : INotificationComposer<PasswordChangedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        PasswordChangedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var subject = await subjects.GetAsync(new(notification.SubjectId), cancellationToken);
        return subject is { Account: { Email: { } email } account }
            ? PasswordChangedMail.Write(email, account.Locale, console.ForgotPassword)
            : Result.Of<Notification?>(null);
    }
}
