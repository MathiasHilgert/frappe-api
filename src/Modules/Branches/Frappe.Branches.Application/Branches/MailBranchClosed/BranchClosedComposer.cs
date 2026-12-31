using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.MailBranchClosed;

/// <summary>
/// Writes to each owner what somebody decided, while it is still so. What was decided later has a mail of its own, with
/// the name of whoever did that.
/// </summary>
internal sealed class BranchClosedComposer(BranchMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<BranchClosedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        BranchClosedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.FindAsync(
            new(notification.BranchId),
            notification.PersonId,
            notification.ById,
            cancellationToken
        );
        if (found.IsFailure)
            return found.Error;

        if (found.Value is not { } mail || mail.Stored.Branch.ClosingDecidedAt != notification.DecidedAt)
            return Result.Of<Notification?>(null);

        var page = console.Branch(caller.TenantId!.Value.Value, new(notification.BranchId));
        return BranchClosedMail.Write(mail, notification.LastDay, page);
    }
}
