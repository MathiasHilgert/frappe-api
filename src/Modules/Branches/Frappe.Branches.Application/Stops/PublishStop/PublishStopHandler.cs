using Frappe.Branches.Application.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Stops.PublishStop;

internal sealed class PublishStopHandler(HeldSchedules schedules, TimeProvider time)
    : ICommandHandler<PublishStop, Result>
{
    public async ValueTask<Result> Handle(PublishStop command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        return held.Value.Schedule.PublishStop(command.StopId, held.Value.IsInService, time.GetUtcNow());
    }
}
