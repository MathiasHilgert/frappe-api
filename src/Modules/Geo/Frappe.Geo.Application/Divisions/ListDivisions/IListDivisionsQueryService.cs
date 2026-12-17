using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;

namespace Frappe.Geo.Application.Divisions.ListDivisions;

internal interface IListDivisionsQueryService
{
    Task<bool> HasCountryAsync(CountryCode country, CancellationToken cancellationToken);

    /// <summary>Whether that country names that level, in use or retired.</summary>
    Task<bool> HasKindAsync(CountryCode country, string kind, CancellationToken cancellationToken);

    /// <summary>Whether that country has that division, in use or retired.</summary>
    Task<bool> HasDivisionAsync(CountryCode country, DivisionCode division, CancellationToken cancellationToken);

    /// <summary>At most <paramref name="take"/> in name order, after the first <paramref name="skip"/>.</summary>
    Task<IReadOnlyList<DivisionSummary>> ListAsync(
        DivisionFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken
    );

    /// <summary>How many there are, on every page.</summary>
    Task<long> CountAsync(DivisionFilter filter, CancellationToken cancellationToken);
}
