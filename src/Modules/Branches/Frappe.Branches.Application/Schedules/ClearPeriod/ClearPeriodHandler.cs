using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.ClearPeriod;

internal sealed class ClearPeriodHandler(HeldSchedules schedules, TimeProvider time)
    : ICommandHandler<ClearPeriod, Result>
{
    public async ValueTask<Result> Handle(ClearPeriod command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        return held.Value.Schedule.Unload(command.PeriodId, held.Value.IsInService, time.GetUtcNow());
    }
}
