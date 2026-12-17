using Frappe.Geo.Application.Catalogue;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Currencies.ListCurrencies;

internal sealed class ListCurrenciesHandler(IListCurrenciesQueryService currencies, ICurrentLocale current)
    : IQueryHandler<ListCurrencies, Result<OffsetPage<CurrencySummary>>>
{
    public async ValueTask<Result<OffsetPage<CurrencySummary>>> Handle(
        ListCurrencies query,
        CancellationToken cancellationToken
    )
    {
        var stored = await currencies.ListAsync(cancellationToken);
        return NamedPage.Of(
            stored.Select(one => new CurrencySummary(one.Code, one.Name.For(current.Locale), one.Decimals)),
            one => one.Name,
            one => one.Code,
            query.Page
        );
    }
}
