namespace Frappe.Branches.Contracts.Data;

/// <summary>A day of work that is not like the others: this replaces it whole.</summary>
/// <param name="Date">The day.</param>
/// <param name="IsAllDay">Whether it is open from its start to its end.</param>
/// <param name="Shifts">When it is open. With none it is closed, unless it is open all day.</param>
/// <param name="Services">The ways of serving that have something of their own that day.</param>
public sealed record SpecialDateData(
    DateOnly Date,
    bool IsAllDay,
    IReadOnlyList<ShiftData> Shifts,
    IReadOnlyList<ServiceDateData> Services
);
