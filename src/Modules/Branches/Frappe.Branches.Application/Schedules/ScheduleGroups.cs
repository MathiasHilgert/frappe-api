using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Does the same in several branches, and tells what happened in each: one that cannot never stops the others.</summary>
internal sealed class ScheduleGroups(HeldSchedules schedules, TimeProvider time)
{
    public async ValueTask<GroupResponse> EachAsync(
        IReadOnlyList<BranchId> branches,
        Func<HeldSchedule, DateTimeOffset, Result> load,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(load);
        var held = await schedules.HoldAsync(branches, cancellationToken);

        // Now is when they are all held: whoever was changing one of them is done.
        var now = time.GetKeptNow();
        return new([.. branches.Select(id => ResultOf(id, held[id], one => load(one, now)))]);
    }

    private static GroupResult ResultOf(BranchId id, Result<HeldSchedule> held, Func<HeldSchedule, Result> load)
    {
        var result = held.IsFailure ? held.Error : load(held.Value);
        if (result.IsSuccess)
            return new(id.Value, GroupOutcome.Loaded, Code: null, Detail: null);

        return result.Error.Code switch
        {
            BranchErrors.NotFoundCode => new(id.Value, GroupOutcome.NotFound, Code: null, Detail: null),
            TimetableErrors.AlreadyLoadedCode or TimetableErrors.PeriodOverlapsCode => new(
                id.Value,
                GroupOutcome.AlreadyHasOne,
                Code: null,
                Detail: null
            ),
            var code => new(id.Value, GroupOutcome.Refused, code, result.Error.Message),
        };
    }
}
