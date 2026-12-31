namespace Frappe.Geo.Contracts;

/// <summary>A holiday, for whoever only follows when it is kept.</summary>
/// <param name="Calendar">The country or division whose calendar lists it, by its code.</param>
/// <param name="Key">What tells it from the other holidays of its calendar, from year to year.</param>
/// <param name="Date">The day it is kept.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsDayOff">Whether the law gives the day off.</param>
/// <param name="IsCommercial">Whether it is a day that people buy, as Mother's Day.</param>
/// <param name="Community">The community it applies to, when it applies to one.</param>
public sealed record GeoKeptHoliday(
    string Calendar,
    string Key,
    DateOnly Date,
    string Name,
    bool IsDayOff,
    bool IsCommercial,
    string? Community
);
