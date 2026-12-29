namespace Frappe.Branches.Contracts.Data;

/// <summary>What a way of serving has of its own. None is the one of the branch.</summary>
/// <param name="Service"><c>eat_in</c>, <c>pickup</c> or <c>delivery</c>.</param>
/// <param name="Week">Its own week.</param>
/// <param name="LastOrderMinutes">Its own last order.</param>
public sealed record ServiceHoursData(string Service, IReadOnlyList<DayData>? Week, int? LastOrderMinutes);
