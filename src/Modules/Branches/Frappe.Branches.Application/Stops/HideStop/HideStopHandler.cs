using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.HideStop;

internal sealed class HideStopHandler(IScheduleRepository schedules, IBranchReader branches, TimeProvider time)
    : ICommandHandler<HideStop, Result>
{
    public async ValueTask<Result> Handle(HideStop command, CancellationToken cancellationToken)
    {
        // Also of a branch that is closed for good, which nothing else changes the time of.
        if (await schedules.HoldAsync(command.BranchId, cancellationToken) is not { } schedule)
            return BranchErrors.NotFound(command.BranchId);

        if (await branches.FindBranchAsync(command.BranchId, cancellationToken) is not { } stored)
            return BranchErrors.NotFound(command.BranchId);

        // One whose last day passed works no more, though nobody wrote it down yet: others hear of it as closed.
        var now = time.GetUtcNow();
        var today = schedule.AsTimetable(stored.HasStops).DayOf(now);
        var isInService = stored.Branch.Life.StateOn(today) is BranchState.InService;
        return schedule.HideStop(command.StopId, isInService, now);
    }
}
