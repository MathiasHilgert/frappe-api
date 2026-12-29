using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules.LoadPeriod;

internal sealed class LoadPeriodHandler(ScheduleGroups groups, ClosingReasons reasons)
    : ICommandHandler<LoadPeriod, Result<GroupResponse>>
{
    public async ValueTask<Result<GroupResponse>> Handle(LoadPeriod command, CancellationToken cancellationToken)
    {
        if (await reasons.RefusalOfAsync(command.Period.Reason, cancellationToken) is { } refused)
            return refused;

        // Each branch has its own: changing one never changes the others.
        return await groups.EachAsync(
            command.BranchIds,
            (held, now) =>
                held.Schedule.Load(command.Period.ForAnother(), command.Loading, held.HasStops, held.IsInService, now),
            cancellationToken
        );
    }
}
