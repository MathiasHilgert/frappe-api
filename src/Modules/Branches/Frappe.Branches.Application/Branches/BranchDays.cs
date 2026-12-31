using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Branches;

/// <summary>Which day of work it is in a branch, which its schedule says.</summary>
internal sealed class BranchDays(IBranchReader branches)
{
    /// <summary>The days of work of one that is there: whoever asks holds its row, or has just read it.</summary>
    public async ValueTask<Timetable> OfAsync(BranchId id, CancellationToken cancellationToken)
    {
        var stored = (await branches.FindAsync(id, cancellationToken))!;
        return stored.Schedule.AsTimetable(stored.HasStops);
    }

    /// <summary>
    /// The day to judge whether its last one passed. One that has none never closes by itself, so any day will do and nobody is
    /// asked.
    /// </summary>
    public async ValueTask<DateOnly> TodayOfAsync(
        Branch branch,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(branch);
        return branch.LastDay is null
            ? DateOnly.FromDateTime(now.UtcDateTime)
            : (await OfAsync(branch.Id, cancellationToken)).DayOf(now);
    }

    /// <summary>
    /// Writes down that the last day of a branch ended, when nobody did yet: others hear of it before anything else that happens
    /// to it.
    /// </summary>
    public async ValueTask SettleAsync(Branch branch, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(branch);
        if (branch.LastDay is not { } last || branch.ClosedForGoodAt is not null)
            return;

        var timetable = await OfAsync(branch.Id, cancellationToken);
        branch.Settle(timetable.DayOf(now), timetable.BoundsOf(last).End);
    }
}
