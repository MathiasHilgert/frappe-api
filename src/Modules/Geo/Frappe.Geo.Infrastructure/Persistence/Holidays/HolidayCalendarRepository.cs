using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Holidays;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Holidays;

internal sealed class HolidayCalendarRepository(GeoDbContext context) : IHolidayCalendarRepository
{
    public Task<HolidayCalendar?> GetAsync(HolidayCalendarId id, CancellationToken cancellationToken) =>
        context
            .HolidayCalendars.Include(calendar => calendar.Holidays)
            .FirstOrDefaultAsync(calendar => calendar.Id == id, cancellationToken);

    public void Add(HolidayCalendar calendar) => context.HolidayCalendars.Add(calendar);
}
