using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.SetHours;

internal sealed class SetHoursHandler(HeldSchedules schedules, DayMoments moments, TimeProvider time)
    : ICommandHandler<SetHours, Result>
{
    public async ValueTask<Result> Handle(SetHours command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var (schedule, hasStops, branch) = held.Value;
        if (await moments.RefusalOfAsync(command.Hours, schedule, cancellationToken) is { } refused)
            return refused;

        return schedule.Plan(command.Hours, hasStops, held.Value.IsInService, branch.Offers, time.GetUtcNow());
    }
}
