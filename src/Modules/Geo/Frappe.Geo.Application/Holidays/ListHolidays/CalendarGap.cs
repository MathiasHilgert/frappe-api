namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>A place and a year with no calendar loaded.</summary>
/// <param name="Place">The country or division.</param>
/// <param name="Year">The year.</param>
internal sealed record CalendarGap(HolidayPlace Place, int Year);
