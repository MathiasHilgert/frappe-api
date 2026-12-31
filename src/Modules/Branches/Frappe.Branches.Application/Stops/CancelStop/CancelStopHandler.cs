using Frappe.Branches.Application.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.CancelStop;

internal sealed class CancelStopHandler(HeldSchedules schedules, TimeProvider time)
    : ICommandHandler<CancelStop, Result>
{
    public async ValueTask<Result> Handle(CancelStop command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        return held.Value.Schedule.Cancel(
            command.StopId,
            command.Date,
            isCancelled: true,
            held.Value.IsInService,
            time.GetUtcNow()
        );
    }
}
