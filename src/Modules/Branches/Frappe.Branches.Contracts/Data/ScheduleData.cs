namespace Frappe.Branches.Contracts.Data;

/// <summary>Everything loaded about the time of a branch.</summary>
/// <param name="DayRules">In which time zone it is and when its day of work ends, each from a day on. The first counts
/// since ever.</param>
/// <param name="Hours">Its normal week; none for a food truck.</param>
/// <param name="NextHours">Its normal week from a day to come on; none when nothing changes.</param>
/// <param name="Periods">Days in a row that are closed or have hours of their own, and did not end yet.</param>
/// <param name="Stops">Where a food truck still goes, the next one first.</param>
/// <param name="SpecialDates">The days that are not like the others, from today on.</param>
/// <param name="InForce">What was paused, or opened outside its hours, and goes on. Of two of the same moment, the last
/// one wins.</param>
public sealed record ScheduleData(
    IReadOnlyList<DayRuleData> DayRules,
    HoursData? Hours,
    NextHoursData? NextHours,
    IReadOnlyList<PeriodData> Periods,
    IReadOnlyList<StopData> Stops,
    IReadOnlyList<SpecialDateData> SpecialDates,
    IReadOnlyList<LiveData> InForce
);
