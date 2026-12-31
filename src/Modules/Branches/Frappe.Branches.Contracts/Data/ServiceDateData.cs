namespace Frappe.Branches.Contracts.Data;

/// <summary>What a way of serving has of its own on a date.</summary>
/// <param name="Service"><c>eat_in</c>, <c>pickup</c> or <c>delivery</c>.</param>
/// <param name="IsAllDay">Whether it is open from the start of the day of work to its end.</param>
/// <param name="Shifts">When it is open. With none it is closed, unless it is open all day.</param>
public sealed record ServiceDateData(string Service, bool IsAllDay, IReadOnlyList<ShiftData> Shifts);
