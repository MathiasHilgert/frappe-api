using Frappe.Geo.Contracts;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.ListHolidaysOfLocalities;

internal sealed class ListHolidaysOfLocalitiesHandler(IKeptHolidaysQueryService holidays)
    : IQueryHandler<ListHolidaysOfLocalities, Result<GeoHolidaysOfLocalities>>
{
    public async ValueTask<Result<GeoHolidaysOfLocalities>> Handle(
        ListHolidaysOfLocalities query,
        CancellationToken cancellationToken
    )
    {
        LocalityCode[] asked = [.. query.Localities.Distinct()];
        if (asked.Length > IGeoFacade.MaxPlacesOfHolidays)
            return HolidaySpan.TooManyPlaces;

        if (asked.Length == 0)
            return new GeoHolidaysOfLocalities([], [], []);

        var localities = await holidays.CalendarsOfAsync(asked, cancellationToken);
        if (localities.Count < asked.Length)
            return LocalityErrors.NotFoundAs("localityCodes");

        var span = query.Span;
        string[] places = [.. localities.SelectMany(one => one.Calendars).Distinct(StringComparer.Ordinal)];
        return new GeoHolidaysOfLocalities(
            await holidays.ListAsync(places, span, cancellationToken),
            localities,
            await holidays.LoadedAsync(places, span, cancellationToken)
        );
    }
}
