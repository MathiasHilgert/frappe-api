namespace Frappe.Branches.Contracts.Data;

/// <summary>From one hour to another. One that does not end after it starts ends on the next day.</summary>
public sealed record ShiftData(TimeOnly From, TimeOnly To);
