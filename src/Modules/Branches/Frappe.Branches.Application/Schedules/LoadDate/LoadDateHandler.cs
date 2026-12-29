using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.LoadDate;

internal sealed class LoadDateHandler(ScheduleGroups groups, ClosingReasons reasons)
    : ICommandHandler<LoadDate, Result<GroupResponse>>
{
    public async ValueTask<Result<GroupResponse>> Handle(LoadDate command, CancellationToken cancellationToken)
    {
        if (await reasons.RefusalOfAsync(command.Date.Reason, cancellationToken) is { } refused)
            return refused;

        return await groups.EachAsync(
            command.BranchIds,
            (held, now) => held.Schedule.Load(command.Date, command.Loading, held.HasStops, held.IsInService, now),
            cancellationToken
        );
    }
}
