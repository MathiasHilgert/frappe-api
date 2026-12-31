namespace Frappe.Branches.Application.Schedules;

/// <summary>A part of a day of work with a name, cut to the hours of that day.</summary>
/// <param name="Moment">Its code in <c>/v1/branch-options</c>.</param>
/// <param name="From">When it starts, with the offset of the branch.</param>
/// <param name="To">When it ends.</param>
internal sealed record ShownMomentOfADay(string Moment, DateTimeOffset From, DateTimeOffset To);
