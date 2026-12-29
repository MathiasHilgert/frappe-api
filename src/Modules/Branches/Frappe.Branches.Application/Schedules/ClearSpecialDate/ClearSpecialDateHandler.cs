using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.ClearSpecialDate;

internal sealed class ClearSpecialDateHandler(HeldSchedules schedules, TimeProvider time)
    : ICommandHandler<ClearSpecialDate, Result>
{
    public async ValueTask<Result> Handle(ClearSpecialDate command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        return held.Value.Schedule.Unload(command.Date, held.Value.IsInService, time.GetUtcNow());
    }
}
