using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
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

        return Held(schedule, stored);
    }

    /// <summary>
    /// The same for several, always in the order of their ids, so two groups never wait for each other in a circle. Every one is
    /// answered, also what is not there.
    /// </summary>
    public async ValueTask<IReadOnlyDictionary<BranchId, Result<HeldSchedule>>> HoldAsync(
        IReadOnlyCollection<BranchId> ids,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var held = (await schedules.HoldAsync(ids, cancellationToken)).ToDictionary(schedule => schedule.Id);
        var stored = (await branches.FindBranchesAsync(ids, cancellationToken)).ToDictionary(one => one.Branch.Id);
        return ids.Distinct()
            .ToDictionary(
                id => id,
                id =>
                    held.TryGetValue(id, out var schedule) && stored.TryGetValue(id, out var branch)
                        ? Held(schedule, branch)
                        : BranchErrors.NotFound(id)
            );
    }

    private Result<HeldSchedule> Held(Schedule schedule, TypedBranch stored)
    {
        var today = schedule.AsTimetable(stored.HasStops).DayOf(time.GetUtcNow());
        return stored.Branch.Life.StateOn(today) is BranchState.ClosedForGood
            ? BranchErrors.ClosedForGood
            : new HeldSchedule(schedule, stored.HasStops, stored.Branch);
    }
}
