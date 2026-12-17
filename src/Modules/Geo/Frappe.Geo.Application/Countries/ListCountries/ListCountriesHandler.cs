using Frappe.Geo.Application.Catalogue;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Countries.ListCountries;

internal sealed class ListCountriesHandler(IListCountriesQueryService countries, ICurrentLocale current)
    : IQueryHandler<ListCountries, Result<OffsetPage<CountrySummary>>>
{
    public async ValueTask<Result<OffsetPage<CountrySummary>>> Handle(
        ListCountries query,
        CancellationToken cancellationToken
    )
    {
        var stored = await countries.ListAsync(cancellationToken);
        return NamedPage.Of(
            stored.Select(one => new CountrySummary(one.Code, one.Name.For(current.Locale))),
            one => one.Name,
            one => one.Code,
            query.Page
        );
    }
}
