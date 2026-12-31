using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.SetDayEnd;

internal sealed class SetDayEndHandler(HeldSchedules schedules, TimeProvider time) : ICommandHandler<SetDayEnd, Result>
{
    public async ValueTask<Result> Handle(SetDayEnd command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        return held.Value.Schedule.EndDayAt(command.EndsAt, held.Value.Scheduled, time.GetUtcNow());
    }
}
