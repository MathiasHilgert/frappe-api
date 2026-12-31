using Frappe.Branches.Domain.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.SetPeriod;

internal sealed class SetPeriodHandler(HeldSchedules schedules, ClosingReasons reasons, TimeProvider time)
    : ICommandHandler<SetPeriod, Result>
{
    public async ValueTask<Result> Handle(SetPeriod command, CancellationToken cancellationToken)
    {
        var held = await schedules.HoldAsync(command.BranchId, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        if (await reasons.RefusalOfAsync(command.Period.Reason, cancellationToken) is { } refused)
            return refused;

        return held.Value.Schedule.Load(
            command.Period,
            Loading.LeavesWhatThereIs,
            held.Value.HasStops,
            held.Value.IsInService,
            time.GetUtcNow()
        );
    }
}
