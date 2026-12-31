using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Starts what somebody changes at the moment.</summary>
internal sealed class LiveChanges(HeldSchedules schedules, TimeProvider time)
{
    public async ValueTask<Result<LiveChangeResponse>> StartAsync(
        BranchId branch,
        LiveScope scope,
        bool isOpen,
        LiveEnd until,
        ClosingReasonCode? reason,
        CancellationToken cancellationToken
    )
    {
        var held = await schedules.HoldAsync(branch, cancellationToken);
        if (held.IsFailure)
            return held.Error;

        var (schedule, hasStops, stored) = held.Value;
        var timetable = schedule.AsTimetable(hasStops);

        // As the database keeps it. A second would not do: of two things done in the same one, the last one wins.
        var now = time.GetKeptNow();
        var today = timetable.DayOf(now);
        if (stored.Life.StateOn(today) is not BranchState.InService)
            return BranchErrors.NotInService;

        if (scope.AsService() is { } service && !stored.Offers.Contains(service))
            return TimetableErrors.LiveNotOffered;

        LiveChange change = new(
            LiveChangeId.New(),
            scope.AsService(),
            isOpen,
            now,
            until.Of(now.StartOfSecond(), timetable.BoundsOf(today).End),
            reason
        );
        var changed = schedule.Change(change, hasStops, now);
        return changed.IsFailure ? changed.Error : LiveChangeResponse.Of(changed.Value, timetable);
    }
}
