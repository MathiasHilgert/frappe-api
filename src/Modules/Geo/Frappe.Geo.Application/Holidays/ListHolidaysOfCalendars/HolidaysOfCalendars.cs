using Frappe.Geo.Contracts;

namespace Frappe.Geo.Application.Holidays.ListHolidaysOfCalendars;

/// <summary>What some calendars list in a year at most, by date: there is no page to turn.</summary>
internal sealed record HolidaysOfCalendars(IReadOnlyList<GeoKeptHoliday> Holidays);
