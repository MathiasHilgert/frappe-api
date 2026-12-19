using Frappe.Geo.Application.Currencies.ListCurrencies;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Currencies;

internal sealed class ListCurrenciesQueryService(GeoDbContext context) : IListCurrenciesQueryService
{
    public async Task<IReadOnlyList<CurrencyName>> ListAsync(CancellationToken cancellationToken) =>
        await context
            .Currencies.AsNoTracking()
            .Where(currency => !currency.IsRetired)
            .Select(currency => new CurrencyName(currency.Id.Value, currency.Name, currency.Decimals))
            .ToListAsync(cancellationToken);
}
