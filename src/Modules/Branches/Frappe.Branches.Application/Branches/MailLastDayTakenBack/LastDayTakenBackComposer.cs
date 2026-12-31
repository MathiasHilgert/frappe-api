using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.MailLastDayTakenBack;

/// <summary>Writes to each owner, while it is still so: what was decided later has a mail of its own.</summary>
internal sealed class LastDayTakenBackComposer(BranchMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<LastDayTakenBackNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        LastDayTakenBackNotification notification,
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
        return LastDayTakenBackMail.Write(mail, notification.LastDay, page);
    }
}
