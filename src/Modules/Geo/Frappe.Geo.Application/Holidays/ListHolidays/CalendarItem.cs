using Frappe.Geo.Application.Places;
using Frappe.Geo.Domain.Holidays;

namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>A calendar of a place and a year, and how far to trust it.</summary>
/// <param name="Place">The country or division.</param>
/// <param name="Year">The year.</param>
/// <param name="Status">
/// How far to trust it. It speaks of the year as a whole: each day says by itself whether it may still move.
/// </param>
/// <param name="Source">Where its dates come from.</param>
/// <param name="CheckedAt">When it was last compared with its sources.</param>
internal sealed record CalendarItem(
    PlaceReference Place,
    int Year,
    CalendarStatus Status,
    string Source,
    DateTimeOffset CheckedAt
);
