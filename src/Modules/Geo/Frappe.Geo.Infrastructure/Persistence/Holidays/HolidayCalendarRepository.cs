using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Holidays;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Holidays;

internal sealed class HolidayCalendarRepository(GeoDbContext context) : IHolidayCalendarRepository
{
    public Task<HolidayCalendar?> GetAsync(HolidayCalendarId id, CancellationToken cancellationToken) =>
        context
            .HolidayCalendars.Include(calendar => calendar.Holidays)
            .FirstOrDefaultAsync(calendar => calendar.Id == id, cancellationToken);

    public async Task<IReadOnlyList<HolidayCalendar>> ListFromAsync(
        CountryCode country,
        int year,
        CancellationToken cancellationToken
    ) =>
        await context
            .HolidayCalendars.Include(calendar => calendar.Holidays)
            .Where(calendar => calendar.Country == country && calendar.Year >= year)
            .ToListAsync(cancellationToken);

    public void Add(HolidayCalendar calendar) => context.HolidayCalendars.Add(calendar);

    public void Remove(HolidayCalendar calendar) => context.HolidayCalendars.Remove(calendar);
}
