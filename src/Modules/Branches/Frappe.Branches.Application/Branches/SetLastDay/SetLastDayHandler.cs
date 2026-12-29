using Frappe.Branches.Application.Branches.MailBranchClosed;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.SetLastDay;

internal sealed class SetLastDayHandler(
    IBranchRepository branches,
    IBranchOptions options,
    BranchMails mails,
    BranchDays days,
    TimeProvider time
) : ICommandHandler<SetLastDay, Result>
{
    public async ValueTask<Result> Handle(SetLastDay command, CancellationToken cancellationToken)
    {
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        if (
            await options.FindReasonAsync(command.Reason, cancellationToken)
            is not { IsForGood: true, IsRetired: false }
        )
            return BranchErrors.Together(("reason", ClosingReasonCode.Unknown))!;

        var now = time.GetUtcNow();
        var today = (await days.OfAsync(branch.Id, cancellationToken)).DayOf(now);
        var before = branch.LastDay;
        var set = branch.SetLastDay(command.Date, command.Reason, today, now);
        if (set.IsFailure || branch.LastDay == before)
            return set;

        return await mails.SendToOwnersAsync(
            (owner, who) => new BranchClosedNotification(branch.Id.Value, owner, who, branch.LastDay, ClosedAt: null),
            cancellationToken
        );
    }
}
