using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.EndLiveChange;

internal sealed class EndLiveChangeHandler(HeldSchedules schedules, TimeProvider time)
    : ICommandHandler<EndLiveChange, Result>
{
    public async ValueTask<Result> Handle(EndLiveChange command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        return held.Value.Schedule.End(command.ChangeId, command.IsOpen, held.Value.HasStops, time.GetKeptNow());
    }
}
