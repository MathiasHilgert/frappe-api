namespace Frappe.Branches.Contracts.Data;

/// <summary>Everything loaded about the time of a branch.</summary>
/// <param name="DayRules">In which time zone it is and when its day of work ends, each from a day on. The first counts since ever.</param>
/// <param name="Hours">Its normal week; none for a food truck.</param>
public sealed record ScheduleData(IReadOnlyList<DayRuleData> DayRules, HoursData? Hours);
