using Frappe.Identity.Application.Ports;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.EmailChanges.MailEmailChanged;

/// <summary>It goes to the address the account had: whoever took the account reads the new one.</summary>
internal sealed class EmailChangedComposer(
    IEmailChangeRepository changes,
    ISubjectRepository subjects,
    ISupport support
) : INotificationComposer<EmailChangedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        EmailChangedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var change = await changes.GetAsync(new(notification.EmailChangeId), cancellationToken);
        if (change is not { PreviousEmail: { } previous })
            return Result.Of<Notification?>(null);

        return await subjects.GetAsync(change.SubjectId, cancellationToken) is { Account: { } account }
            ? EmailChangedMail.Write(previous, account.Locale, support.Address)
            : Result.Of<Notification?>(null);
    }
}
