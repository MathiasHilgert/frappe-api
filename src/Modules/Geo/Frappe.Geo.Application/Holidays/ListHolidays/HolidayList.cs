namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>The holidays of the span, the calendars they come from, and those that are not loaded.</summary>
/// <param name="Holidays">The holidays, by date.</param>
/// <param name="Calendars">Each calendar that covers part of the span.</param>
/// <param name="Missing">Each place and year the span covers with no calendar: unknown, not free of holidays.</param>
internal sealed record HolidayList(
    IReadOnlyList<HolidayItem> Holidays,
    IReadOnlyList<CalendarItem> Calendars,
    IReadOnlyList<CalendarGap> Missing
);
