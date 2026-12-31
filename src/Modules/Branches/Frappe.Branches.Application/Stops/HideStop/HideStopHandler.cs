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

        // Others hear this too when it is closed: they may show the place. One in preparation tells nothing, also when
        // it worked before.
        var isHeardOf = stored.Branch.Life.State is not BranchState.InPreparation;
        return schedule.HideStop(command.StopId, isHeardOf, time.GetUtcNow());
    }
}
