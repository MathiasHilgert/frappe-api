using Frappe.Branches.Domain.Branches;
using Frappe.Geo.Contracts;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays;

/// <summary>Asks Geo for the holidays of the cities of some branches.</summary>
internal sealed class HolidaysOfPlaces(IGeoFacade geo)
{
    /// <summary>
    /// The last day of a year that starts one day. Geo answers of no more, and one in four has a day more.
    /// </summary>
    public static DateOnly LastOfTheYear(DateOnly first) => first.AddYears(1).AddDays(-1);

    /// <summary>One question for all of them, however many cities they are in.</summary>
    /// <param name="branches">The branches.</param>
    /// <param name="first">The first day.</param>
    /// <param name="last">The last one, a year later at most.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    public async ValueTask<Result<KeptHolidays>> OfAsync(
        IEnumerable<Branch> branches,
        DateOnly first,
        DateOnly last,
        CancellationToken cancellationToken
    )
    {
        string[] cities = [.. branches.Select(branch => branch.Locality.Value).Distinct(StringComparer.Ordinal)];
        var found = await geo.ListHolidaysOfLocalitiesAsync(cities, first, last, cancellationToken);
        return found.IsSuccess ? new KeptHolidays(found.Value, first, last) : found.Error;
    }
}
