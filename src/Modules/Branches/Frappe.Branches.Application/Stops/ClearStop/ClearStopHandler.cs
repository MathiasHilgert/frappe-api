using Frappe.Branches.Application.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.ClearStop;

internal sealed class ClearStopHandler(HeldSchedules schedules, TimeProvider time) : ICommandHandler<ClearStop, Result>
{
    public async ValueTask<Result> Handle(ClearStop command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        return held.Value.Schedule.Unload(command.StopId, held.Value.IsInService, time.GetUtcNow());
    }
}
