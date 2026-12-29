using Frappe.Geo.Application.Places;

namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>A holiday, as anyone reads it.</summary>
/// <param name="Key">What tells it from the other holidays of its place, from year to year.</param>
/// <param name="Place">The country or division whose calendar lists it.</param>
/// <param name="Date">The day it is kept.</param>
/// <param name="OriginalDate">The day it commemorates, when it is kept on another.</param>
/// <param name="Name">Its name.</param>
/// <param name="Category">Its category.</param>
/// <param name="IsDayOff">Whether the law gives the day off.</param>
/// <param name="IsCommercial">Whether it is a day that people buy, as Mother's Day.</param>
/// <param name="Community">The community it applies to, when it applies to one.</param>
/// <param name="IsProvisional">
/// Whether the official source of its category may still move it. A day no official source speaks of, such as a
/// commercial date, is never provisional, even in a year whose calendar is.
/// </param>
internal sealed record HolidayItem(
    string Key,
    PlaceReference Place,
    DateOnly Date,
    DateOnly? OriginalDate,
    string Name,
    HolidayCategoryReference Category,
    bool IsDayOff,
    bool IsCommercial,
    CommunityReference? Community,
    bool IsProvisional
);
