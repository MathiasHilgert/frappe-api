using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Domain.Schedules;

/// <summary>What other modules hear of the time of a branch, whole: whoever missed one hears it all in the next.</summary>
internal sealed record ScheduleFacts(IReadOnlyList<DayRule> Rules, Hours? Hours);
