using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.SetNextHours;

internal sealed class SetNextHoursHandler(HeldSchedules schedules, TimeProvider time)
    : ICommandHandler<SetNextHours, Result>
{
    public async ValueTask<Result> Handle(SetNextHours command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var (schedule, hasStops, branch) = held.Value;
        return schedule.PlanNext(command.Next, hasStops, held.Value.IsInService, branch.Offers, time.GetUtcNow());
    }
}
