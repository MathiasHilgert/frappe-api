namespace Frappe.Branches.Domain.Timetables;

/// <summary>What a way of serving has of its own. What it does not say is the one of the branch.</summary>
/// <param name="Week">It may go beyond the hours of the branch.</param>
/// <param name="LastOrder">How long before its closing it takes the last order.</param>
internal sealed record ServiceHours(Week? Week, LastOrder? LastOrder);
