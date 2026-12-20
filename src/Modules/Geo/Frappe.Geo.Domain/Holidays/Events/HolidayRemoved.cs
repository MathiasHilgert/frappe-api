using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays.Events;

/// <summary>A holiday of a calendar is no longer one.</summary>
internal sealed record HolidayRemoved(
    HolidayCalendarId Calendar,
    CountryCode Country,
    DivisionCode? Division,
    string Key,
    DateOnly PreviousDate,
    string Category,
    bool IsOfficial
) : IDomainEvent;
