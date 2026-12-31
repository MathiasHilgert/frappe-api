using Frappe.Branches.Application.Branches.MailLastDayTakenBack;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.TakeBackLastDay;

internal sealed class TakeBackLastDayHandler(
    IBranchRepository branches,
    BranchDays days,
    BranchMails mails,
    TimeProvider time
) : ICommandHandler<TakeBackLastDay, Result>
{
    public async ValueTask<Result> Handle(TakeBackLastDay command, CancellationToken cancellationToken)
    {
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        var now = time.GetUtcNow();
        var before = branch.LastDay;
        var taken = branch.TakeBackLastDay(await days.TodayOfAsync(branch, now, cancellationToken), now);
        if (taken.IsFailure || before is not { } lastDay)
            return taken;

        // Every owner was told that it closes.
        return await mails.SendToOwnersAsync(
            (owner, who) => new LastDayTakenBackNotification(branch.Id.Value, owner, who, lastDay, now),
            cancellationToken
        );
    }
}
