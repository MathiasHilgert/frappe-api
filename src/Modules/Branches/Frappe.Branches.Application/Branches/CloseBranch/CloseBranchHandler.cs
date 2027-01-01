using Frappe.Branches.Application.Branches.MailBranchClosed;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Branches.CloseBranch;

internal sealed class CloseBranchHandler(
    IBranchRepository branches,
    IBranchProfileRepository profiles,
    IScheduleRepository schedules,
    IBranchOptions options,
    BranchMails mails,
    TimeProvider time
) : ICommandHandler<CloseBranch, Result>
{
    public async ValueTask<Result> Handle(CloseBranch command, CancellationToken cancellationToken)
    {
        if (await branches.HoldAsync(command.BranchId, cancellationToken) is not { } branch)
            return BranchErrors.NotFound(command.BranchId);

        if (
            await options.FindReasonAsync(command.Reason, cancellationToken)
            is not { IsForGood: true, IsRetired: false }
        )
            return BranchErrors.Together(("reason", ClosingReasonCode.Unknown))!;

        // Whoever edits what it tells of itself saw it working: they are done by now, or they wait and find it closed.
        await profiles.HoldAsync(branch.Id, cancellationToken);

        // It goes with its branch, whose row is held. Now is when both are: whoever was pausing it is done.
        var schedule = (await schedules.HoldAsync(branch.Id, cancellationToken))!;
        var now = time.GetUtcNow();
        var wasInService = branch.Life.State is BranchState.InService;
        var closed = branch.Close(command.Reason, schedule.AsTimetable(hasStops: false).DayOf(now), now);
        if (closed.IsFailure)
            return closed;

        schedule.EndAll(wasInService, now);
        return await mails.SendToOwnersAsync(
            (owner, who) => new BranchClosedNotification(branch.Id.Value, owner, who, LastDay: null, now),
            cancellationToken
        );
    }
}
