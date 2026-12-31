using Frappe.Branches.Application.Branches;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Holidays;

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

    /// <summary>The holidays of its city that it is time to ask for, and that nothing loaded answers.</summary>
    public IEnumerable<Holiday> Awaited(KeptHolidays kept)
    {
        ArgumentNullException.ThrowIfNull(kept);
        return kept.In(Stored.Branch.Locality)
            .Where(KeptHolidays.IsAsked)
            .Select(KeptHolidays.Of)
            .Where(holiday => IsNear(holiday) && holiday.WaitsFor(Timetable, Stored.Branch.Life));
    }

    private bool IsNear(Holiday holiday) =>
        Today <= holiday.Day && holiday.Day <= Today.AddDays(HolidayQuestion.DaysBefore);
}
