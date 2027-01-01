using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// The days of a branch that are not like the others, and what it does on each holiday, which is one of them. It has no
/// list of its own: it changes the dates of its schedule, which is whom everybody asks, and who tells the others.
/// </summary>
/// <param name="dates">The dates of the schedule.</param>
internal sealed class SpecialDateCalendar(List<SpecialDate> dates)
{
    /// <summary>The ones of a day of work or later, the next one first.</summary>
    public IReadOnlyList<SpecialDate> From(DateOnly today) =>
        [.. dates.Where(date => date.Day >= today).OrderBy(date => date.Day)];

    /// <summary>Says what a day is like, whole. It says whether anything changed.</summary>
    /// <param name="date">The day and its plan.</param>
    /// <param name="loading">What is done with what was said of it before.</param>
    /// <param name="timetable">Everything that says when its branch is open.</param>
    /// <param name="now">The instant.</param>
    public Result<bool> Load(SpecialDate date, Loading loading, Timetable timetable, DateTimeOffset now)
    {
        var today = timetable.DayOf(now);
        if (date.Day < today)
            return TimetableErrors.DatePassed;

        if (date.Day > today.AddMonths(Branch.MonthsAhead))
            return TimetableErrors.DateTooFar;

        var before = dates.Find(one => one.Day == date.Day);
        if (before is not null && loading is Loading.LeavesWhatThereIs)
            return TimetableErrors.AlreadyLoaded;

        if (date.Equals(before))
            return false;

        if (before is null && dates.Count(one => one.Day >= today) >= Schedule.MaxDates)
            return TimetableErrors.TooManyDates;

        var accepted = timetable.Accepts(date);
        if (accepted.IsFailure)
            return accepted.Error;

        dates.RemoveAll(one => one.Day == date.Day || one.Day < today.AddDays(-Schedule.DaysOfWhatPassed));

        // The same date is loaded for several branches, and each keeps its own.
        dates.Add(date with { });
        return true;
    }

    /// <summary>That day is as any other again. It says whether anything changed.</summary>
    public Result<bool> Unload(DateOnly day, DateOnly today) =>
        day < today ? TimetableErrors.DatePassed : dates.RemoveAll(date => date.Day == day) > 0;

    /// <summary>It has hours on no date any more: only what closes it stays.</summary>
    public void KeepOnlyClosed() => dates.RemoveAll(date => !date.Plan.IsClosed);

    /// <summary>
    /// Whether a holiday may be answered: what somebody loaded by hand, or for another holiday of that day, is not lost
    /// without being told.
    /// </summary>
    public Result AcceptsAnswer(Holiday holiday, Loading loading, DateOnly today)
    {
        if (holiday.Day < today)
            return TimetableErrors.DatePassed;

        var isOfAnother = dates.Exists(date => date.Day == holiday.Day && date.Answers != holiday.Name);
        return isOfAnother && loading is Loading.LeavesWhatThereIs ? TimetableErrors.AlreadyLoaded : Result.Success;
    }

    /// <summary>
    /// Whether the day is still as an answer left it. The last thing that somebody did counts: one whose day was loaded
    /// or deleted by hand is no answer any more.
    /// </summary>
    public bool Stands(Holiday holiday, HolidayAnswer answer)
    {
        var loaded = dates.Find(date => date.Day == holiday.Day);
        return answer is HolidayAnswer.AsUsual ? loaded is null : loaded?.Answers == holiday.Name;
    }

    /// <summary>
    /// Marks what was loaded for a holiday for somebody to look at, or takes the mark away. It says whether there was
    /// anything to change.
    /// </summary>
    public bool Mark(Holiday holiday, bool needsReview)
    {
        var index = dates.FindIndex(date =>
            date.Day == holiday.Day && date.Answers == holiday.Name && date.NeedsReview != needsReview
        );
        if (index < 0)
            return false;

        dates[index] = dates[index] with { NeedsReview = needsReview };
        return true;
    }
}
