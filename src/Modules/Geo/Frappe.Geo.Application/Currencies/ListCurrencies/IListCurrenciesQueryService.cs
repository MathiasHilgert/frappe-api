namespace Frappe.Geo.Application.Currencies.ListCurrencies;

internal interface IListCurrenciesQueryService
{
    /// <summary>Every currency on offer. There are few by nature, so the page is cut by whoever asks.</summary>
    Task<IReadOnlyList<CurrencyName>> ListAsync(CancellationToken cancellationToken);
}
