using Frappe.Branches.Application.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.RestoreStop;

internal sealed class RestoreStopHandler(HeldSchedules schedules, TimeProvider time)
    : ICommandHandler<RestoreStop, Result>
{
    public async ValueTask<Result> Handle(RestoreStop command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        return held.Value.Schedule.Cancel(
            command.StopId,
            command.Date,
            isCancelled: false,
            held.Value.IsInService,
            time.GetUtcNow()
        );
    }
}
