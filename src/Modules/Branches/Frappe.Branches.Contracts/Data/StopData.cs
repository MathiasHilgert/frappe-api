namespace Frappe.Branches.Contracts.Data;

/// <summary>
/// Where a food truck goes, and when. Its place is never told: only its city, and whether the owners let others see the
/// rest.
/// </summary>
/// <param name="Id">What names it.</param>
/// <param name="Weekday">The day of every week it goes, as <c>monday</c>; none for one that goes once.</param>
/// <param name="FirstDay">The first day of work it goes, or the only one.</param>
/// <param name="LastDay">The last one; none for a weekly one that nobody ended.</param>
/// <param name="Cancelled">The days a weekly one does not go.</param>
/// <param name="Hours">Its hours, of the day it starts.</param>
/// <param name="Locality">The code of its city.</param>
/// <param name="IsPublic">Whether others may see its place.</param>
public sealed record StopData(
    Guid Id,
    string? Weekday,
    DateOnly FirstDay,
    DateOnly? LastDay,
    IReadOnlyList<DateOnly> Cancelled,
    ShiftData Hours,
    string Locality,
    bool IsPublic
);
