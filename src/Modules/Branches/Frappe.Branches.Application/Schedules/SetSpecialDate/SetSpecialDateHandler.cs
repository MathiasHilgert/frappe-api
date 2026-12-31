using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.SetSpecialDate;

internal sealed class SetSpecialDateHandler(HeldSchedules schedules, ClosingReasons reasons, TimeProvider time)
    : ICommandHandler<SetSpecialDate, Result>
{
    public async ValueTask<Result> Handle(SetSpecialDate command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        if (await reasons.RefusalOfAsync(command.Date.Reason, cancellationToken) is { } refused)
            return refused;

        var (schedule, hasStops, _) = held.Value;
        return schedule.Load(command.Date, Loading.Replaces, hasStops, held.Value.IsInService, time.GetUtcNow());
    }
}
