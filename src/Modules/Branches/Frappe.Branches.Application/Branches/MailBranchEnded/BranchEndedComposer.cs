using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.MailBranchEnded;

/// <summary>Writes to each owner that the last day ended, while the branch is still closed since then.</summary>
internal sealed class BranchEndedComposer(BranchMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<BranchEndedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        BranchEndedNotification notification,
        CancellationToken cancellationToken
    )
    {
        var found = await mails.FindAsync(
            new(notification.BranchId),
            notification.PersonId,
            notification.PersonId,
            cancellationToken
        );
        if (found.IsFailure)
            return found.Error;

        if (found.Value is not { } mail || mail.Stored.Branch.ClosedForGoodAt != notification.ClosedAt)
            return Result.Of<Notification?>(null);

        var page = console.Branch(caller.TenantId!.Value.Value, new(notification.BranchId));
        return BranchEndedMail.Write(mail, notification.LastDay, page);
    }
}
