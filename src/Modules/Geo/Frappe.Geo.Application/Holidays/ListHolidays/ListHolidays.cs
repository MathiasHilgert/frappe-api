using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.ListHolidays;

/// <summary>
/// The holidays between two dates of a country, or of a division or a locality of it: the national ones and those
/// of the places above it, or that govern it, that keep their own. It says which calendars are loaded, so a missing
/// one is never read as "no holidays".
/// </summary>
/// <param name="Country">The country.</param>
/// <param name="Division">A division of it, or none.</param>
/// <param name="Locality">A locality of it, or none. With neither, the national holidays only.</param>
/// <param name="From">The first day, included.</param>
/// <param name="To">The last day, included.</param>
[Public]
internal sealed record ListHolidays(
    CountryCode Country,
    DivisionCode? Division,
    LocalityCode? Locality,
    DateOnly From,
    DateOnly To
) : IQuery<Result<HolidayList>>
{
    public const string PlaceInvalidCode = "geo.holidays.place_invalid";

    private static readonly Error PlaceInvalid = Error.Validation(
        PlaceInvalidCode,
        "Name a division or a locality, not both: a locality already says the divisions it is in."
    );

    public static Result<ListHolidays> Create(
        CountryCode country,
        DivisionCode? division,
        LocalityCode? locality,
        DateOnly from,
        DateOnly to
    )
    {
        if (division is not null && locality is not null)
            return PlaceInvalid;

        var span = HolidaySpan.Create(from, to);
        return span.IsSuccess ? new ListHolidays(country, division, locality, from, to) : span.Error;
    }
}
