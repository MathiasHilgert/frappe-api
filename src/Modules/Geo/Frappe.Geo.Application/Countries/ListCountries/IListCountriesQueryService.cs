namespace Frappe.Geo.Application.Countries.ListCountries;

internal interface IListCountriesQueryService
{
    /// <summary>Every country on offer. There are few by nature, so the page is cut by whoever asks.</summary>
    Task<IReadOnlyList<CountryName>> ListAsync(CancellationToken cancellationToken);
}
