namespace Frappe.Branches.Contracts.Data;

/// <summary>When something is open on a day of the week.</summary>
/// <param name="Day"><c>monday</c> to <c>sunday</c>.</param>
/// <param name="IsAllDay">Whether it is open from the start of the day of work to its end.</param>
/// <param name="Shifts">When it is open. With none it is closed, unless it is open all day.</param>
public sealed record DayData(string Day, bool IsAllDay, IReadOnlyList<ShiftData> Shifts);
