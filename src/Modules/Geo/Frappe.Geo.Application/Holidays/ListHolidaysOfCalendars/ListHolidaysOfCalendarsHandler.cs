using Frappe.Geo.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.ListHolidaysOfCalendars;

internal sealed class ListHolidaysOfCalendarsHandler(IKeptHolidaysQueryService holidays)
    : IQueryHandler<ListHolidaysOfCalendars, Result<HolidaysOfCalendars>>
{
    public async ValueTask<Result<HolidaysOfCalendars>> Handle(
        ListHolidaysOfCalendars query,
        CancellationToken cancellationToken
    )
    {
        if (query.Places.Count > IGeoFacade.MaxPlacesOfHolidays)
            return HolidaySpan.TooManyPlaces;

        return query.Places.Count == 0
            ? new HolidaysOfCalendars([])
            : new HolidaysOfCalendars(await holidays.ListAsync(query.Places, query.Span, cancellationToken));
    }
}
