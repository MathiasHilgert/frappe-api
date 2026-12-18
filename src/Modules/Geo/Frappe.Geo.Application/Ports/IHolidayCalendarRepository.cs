using Frappe.Geo.Domain.Holidays;

namespace Frappe.Geo.Application.Ports;

internal interface IHolidayCalendarRepository
{
    Task<HolidayCalendar?> GetAsync(HolidayCalendarId id, CancellationToken cancellationToken);

    void Add(HolidayCalendar calendar);
}
