using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Holidays;

namespace Frappe.Geo.Application.Ports;

internal interface IHolidayCalendarRepository
{
    Task<HolidayCalendar?> GetAsync(HolidayCalendarId id, CancellationToken cancellationToken);

    /// <summary>The calendars of a country from a year on.</summary>
    Task<IReadOnlyList<HolidayCalendar>> ListFromAsync(
        CountryCode country,
        int year,
        CancellationToken cancellationToken
    );

    void Add(HolidayCalendar calendar);

    void Remove(HolidayCalendar calendar);
}
