namespace Frappe.Branches.Application.Schedules;

/// <summary>What happened in each branch of a group, in the order they were sent.</summary>
internal sealed record GroupResponse(IReadOnlyList<GroupResult> Results);
