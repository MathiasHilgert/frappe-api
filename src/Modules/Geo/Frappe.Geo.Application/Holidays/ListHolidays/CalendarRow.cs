using Frappe.Geo.Domain.Holidays;

namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>A calendar as stored, before its place is named.</summary>
/// <param name="Place">The code of its place.</param>
/// <param name="Year">Its year.</param>
/// <param name="Status">Its status.</param>
/// <param name="Source">Where it comes from.</param>
/// <param name="CheckedAt">When it was last read from its source.</param>
internal sealed record CalendarRow(
    string Place,
    int Year,
    CalendarStatus Status,
    string Source,
    DateTimeOffset CheckedAt
);
