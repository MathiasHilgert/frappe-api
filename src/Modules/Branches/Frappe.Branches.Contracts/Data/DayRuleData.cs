namespace Frappe.Branches.Contracts.Data;

/// <summary>What a day of work follows from a day on.</summary>
/// <param name="From">The first one.</param>
/// <param name="TimeZone">The IANA time zone.</param>
/// <param name="EndsAt">The hour of the next day that it ends.</param>
public sealed record DayRuleData(DateOnly From, string TimeZone, TimeOnly EndsAt);
