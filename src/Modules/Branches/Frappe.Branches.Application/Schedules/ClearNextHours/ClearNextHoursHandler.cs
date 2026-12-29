using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.ClearNextHours;

internal sealed class ClearNextHoursHandler(HeldSchedules schedules, TimeProvider time)
    : ICommandHandler<ClearNextHours, Result>
{
    public async ValueTask<Result> Handle(ClearNextHours command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        return held.Value.Schedule.UnplanNext(held.Value.IsInService, held.Value.Branch.Offers, time.GetUtcNow());
    }
}
