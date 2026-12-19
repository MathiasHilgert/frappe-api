using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays.Events;

/// <summary>A holiday of a calendar is kept on another day.</summary>
internal sealed record HolidayMoved(
    HolidayCalendarId Calendar,
    CountryCode Country,
    DivisionCode? Division,
    string Key,
    DateOnly Date,
    DateOnly PreviousDate,
    string Category,
    bool IsOfficial
) : IDomainEvent;
