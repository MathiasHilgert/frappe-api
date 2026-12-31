using Frappe.Branches.Application.Branches;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Holidays.AskHolidays;

/// <summary>A branch that somebody may have to answer for, with its hours at an instant.</summary>
internal sealed class Candidate
{
    public Candidate(StoredBranch stored, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(stored);
        Stored = stored;
        Timetable = stored.Schedule.AsTimetable(stored.HasStops);
        Today = Timetable.DayOf(now);
    }

    public StoredBranch Stored { get; }

    public Timetable Timetable { get; }

    /// <summary>The day of work it is there.</summary>
    public DateOnly Today { get; }

    public bool IsInService => Stored.Branch.Life.StateOn(Today) is BranchState.InService;

    /// <summary>Whether it is time to ask for a holiday.</summary>
    public bool IsNear(Holiday holiday)
    {
        ArgumentNullException.ThrowIfNull(holiday);
        return Today <= holiday.Day && holiday.Day <= Today.AddDays(HolidayQuestion.DaysBefore);
    }
}
