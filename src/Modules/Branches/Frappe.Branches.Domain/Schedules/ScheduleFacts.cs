using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>
/// What other modules hear of the time of a branch, whole: whoever missed one hears it all in the next.
/// </summary>
/// <param name="Rules">In which zone it is and when its day of work ends, each from a day on.</param>
/// <param name="Hours">The normal week.</param>
/// <param name="Next">The normal week from a day to come on.</param>
/// <param name="Periods">Days in a row that are not like the others, from today on.</param>
/// <param name="Stops">Where a food truck still goes, the next one first.</param>
/// <param name="Dates">The days that are not like the others, from today on.</param>
/// <param name="InForce">What was changed at the moment and goes on.</param>
internal sealed record ScheduleFacts(
    IReadOnlyList<DayRule> Rules,
    Hours? Hours,
    NextHours? Next,
    IReadOnlyList<Period> Periods,
    IReadOnlyList<Stop> Stops,
    IReadOnlyList<SpecialDate> Dates,
    IReadOnlyList<LiveChange> InForce
);
