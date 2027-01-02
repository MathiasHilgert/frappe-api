using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Localities.ListLocalities;

internal sealed class ListLocalitiesHandler(IListLocalitiesQueryService localities)
    : IQueryHandler<ListLocalities, Result<OffsetPage<LocalitySummary>>>
{
    public async ValueTask<Result<OffsetPage<LocalitySummary>>> Handle(
        ListLocalities query,
        CancellationToken cancellationToken
    )
    {
        if (!await localities.HasCountryAsync(query.Country, cancellationToken))
            return CountryErrors.NotFound(query.Country);

        // A division the country does not have is told as that: an empty list would say "nothing matches".
        if (
            query.Division is { } division
            && !await localities.HasDivisionAsync(query.Country, division, cancellationToken)
        )
            return DivisionErrors.NotFoundAs("division");

        LocalityFilter filter = new(
            query.Country,
            query.Division,
            string.IsNullOrWhiteSpace(query.Search) ? null : SearchText.Fold(query.Search)
        );
        var total = await localities.CountAsync(filter, cancellationToken);
        if (query.Page.Skip >= total)
            return OffsetPage.From<LocalitySummary>([], query.Page, total);

        var fetched = await localities.ListAsync(filter, query.Page.Skip, query.Page.PageSize, cancellationToken);
        return OffsetPage.From(fetched, query.Page, total);
    }
}
