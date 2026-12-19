using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;

namespace Frappe.Geo.Application.Localities.ListLocalities;

internal interface IListLocalitiesQueryService
{
    Task<bool> HasCountryAsync(CountryCode country, CancellationToken cancellationToken);

    /// <summary>Whether that country has that division, in use or retired.</summary>
    Task<bool> HasDivisionAsync(CountryCode country, DivisionCode division, CancellationToken cancellationToken);

    /// <summary>At most <paramref name="take"/> in name order, after the first <paramref name="skip"/>.</summary>
    Task<IReadOnlyList<LocalitySummary>> ListAsync(
        LocalityFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken
    );

    /// <summary>How many there are, on every page.</summary>
    Task<long> CountAsync(LocalityFilter filter, CancellationToken cancellationToken);
}
