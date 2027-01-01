using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// The days in a row that a branch is closed or has hours of its own. It has no list of its own: it changes the periods
/// of its schedule, which is whom everybody asks, and who tells the others.
/// </summary>
/// <param name="periods">The periods of the schedule.</param>
internal sealed class PeriodCalendar(List<Period> periods)
{
    /// <summary>The ones that did not end before a day of work, the first one first.</summary>
    public IReadOnlyList<Period> From(DateOnly today) =>
        [.. periods.Where(period => !(period.LastDay < today)).OrderBy(period => period.FirstDay)];

    /// <summary>Whether it is a closure that nobody knows when ends.</summary>
    public bool HasNoEnd(PeriodId id) => periods.Find(period => period.Id == id) is { LastDay: null };

    /// <summary>
    /// Says what some days in a row are like, whole, in place of the period with its id. Two never hold the same day:
    /// what another one has on those days is refused, or gives way when this one replaces it. It says whether anything
    /// changed.
    /// </summary>
    /// <param name="period">The days and their hours.</param>
    /// <param name="loading">What is done with the other periods of those days.</param>
    /// <param name="timetable">Everything that says when its branch is open.</param>
    /// <param name="now">The instant.</param>
    public Result<bool> Load(Period period, Loading loading, Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        var before = periods.Find(one => one.Id == period.Id);

        // One that began is said with the first day it had, and changes from today on.
        var isKept = period.FirstDay == before?.FirstDay;
        if (
            period.LastDay < today
            || before?.LastDay < today
            || (!isKept && (period.FirstDay < today || before?.FirstDay < today))
        )
            return TimetableErrors.PeriodPassed;

        var furthest = today.AddMonths(Branch.MonthsAhead);
        if (period.FirstDay > furthest || period.LastDay > furthest)
            return TimetableErrors.DateTooFar;

        var others = periods.Where(one => one.Id != period.Id).ToList();
        var meetsAnother = others.Exists(one => one.Overlaps(period.Days));
        if (loading is Loading.LeavesWhatThereIs && meetsAnother)
            return TimetableErrors.PeriodOverlaps;

        if (period.Equals(before) && !meetsAnother)
            return false;

        // What it was on the days that passed stays as it was.
        IReadOnlyList<Period> pieces = before?.Becoming(period, today) ?? [period with { }];
        var accepted = timetable.Accepts(pieces[^1]);
        if (accepted.IsFailure)
            return accepted.Error;

        List<Period> left = [.. others.SelectMany(one => one.Without(period.Days)), .. pieces];
        if (left.Count(one => !(one.LastDay < today)) > Schedule.MaxPeriods)
            return TimetableErrors.TooManyPeriods;

        periods.Clear();
        periods.AddRange(
            left.Where(one => !(one.LastDay < today.AddDays(-Schedule.DaysOfWhatPassed))).OrderBy(one => one.FirstDay)
        );
        return true;
    }

    /// <summary>
    /// Those days are as any others again. One that began ends yesterday: the days that passed stay as they were. It
    /// says whether anything changed.
    /// </summary>
    public Result<bool> Unload(PeriodId id, DateOnly today)
    {
        var index = periods.FindIndex(period => period.Id == id);
        if (index < 0)
            return false;

        if (periods[index].LastDay < today)
            return TimetableErrors.PeriodPassed;

        var left = periods[index].Without(new(today, Last: null)).ToList();
        periods.RemoveAt(index);
        periods.InsertRange(index, left);
        return true;
    }

    /// <summary>It has hours on no period any more: only what closes it stays.</summary>
    public void KeepOnlyClosed() => periods.RemoveAll(period => period.Hours is not null);
}
