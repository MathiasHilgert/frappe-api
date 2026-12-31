using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Brings the schedule that somebody is about to change.</summary>
internal sealed class HeldSchedules(IScheduleRepository schedules, IBranchReader branches, TimeProvider time)
{
    /// <summary>
    /// Holds the schedule first and looks at its branch after: whoever puts it in service holds this row too, so by now
    /// either they are done or they wait for these hours.
    /// </summary>
    public async ValueTask<Result<HeldSchedule>> HoldAsync(BranchId id, CancellationToken cancellationToken)
    {
        if (await schedules.HoldAsync(id, cancellationToken) is not { } schedule)
            return BranchErrors.NotFound(id);

        if (await branches.FindBranchAsync(id, cancellationToken) is not { } stored)
            return BranchErrors.NotFound(id);

        var today = schedule.AsTimetable(stored.HasStops).DayOf(time.GetUtcNow());
        return stored.Branch.Life.StateOn(today) is BranchState.ClosedForGood
            ? BranchErrors.ClosedForGood
            : new HeldSchedule(schedule, stored.HasStops, stored.Branch);
    }
}
