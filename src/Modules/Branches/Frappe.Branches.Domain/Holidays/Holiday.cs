using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Domain.Holidays;

/// <summary>A holiday on the day it is kept.</summary>
internal sealed record Holiday(string Calendar, string Key, DateOnly Day)
{
    /// <summary>What it is every year.</summary>
    public HolidayName Name => new(Calendar, Key);

    /// <summary>
    /// Whether somebody has to say what a branch does that day: it works by then, nothing was loaded for the day, and
    /// it is in no closed period. A food truck is asked only when it goes somewhere.
    /// </summary>
    public bool WaitsFor(Timetable timetable, BranchLife life)
    {
        ArgumentNullException.ThrowIfNull(timetable);
        ArgumentNullException.ThrowIfNull(life);
        return life.State is BranchState.InService
            && life.ServesOn(Day)
            && !timetable.Dates.ContainsKey(Day)
            && !timetable.Periods.Any(period => period.Hours is null && period.Holds(Day))
            && (!timetable.OpensOnlyAtStops || timetable.Stops.Any(stop => stop.IsOn(Day)));
    }
}
