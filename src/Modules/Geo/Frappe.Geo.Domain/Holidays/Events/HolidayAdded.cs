using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays.Events;

/// <summary>A holiday that was not in its calendar is.</summary>
internal sealed record HolidayAdded(
    HolidayCalendarId Calendar,
    CountryCode Country,
    DivisionCode? Division,
    string Key,
    DateOnly Date,
    string Category,
    bool IsOfficial
) : IDomainEvent;
