using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.MailBranchMoved;

/// <summary>
/// Writes to each owner. The mail never carries the address: it may be a home, and whoever reads it can see it in the
/// console.
/// </summary>
internal sealed class BranchMovedComposer(BranchMails mails, IConsoleLinks console, ICurrentPrincipal caller)
    : INotificationComposer<BranchMovedNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        BranchMovedNotification notification,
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

        if (found.Value is not { } mail)
            return Result.Of<Notification?>(null);

        var page = console.Branch(caller.TenantId!.Value.Value, new(notification.BranchId));
        return BranchMovedMail.Write(mail, notification.MovedAt, page, console.Support);
    }
}
