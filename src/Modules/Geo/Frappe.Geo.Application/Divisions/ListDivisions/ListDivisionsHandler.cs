using System.Diagnostics.CodeAnalysis;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Divisions.ListDivisions;

internal sealed class ListDivisionsHandler(IListDivisionsQueryService divisions)
    : IQueryHandler<ListDivisions, Result<OffsetPage<DivisionSummary>>>
{
    [SuppressMessage(
        "Globalization",
        "CA1308:Normalize strings to uppercase",
        Justification = "Level codes are stored in lower-case letters, which the catalogue files must use."
    )]
    public async ValueTask<Result<OffsetPage<DivisionSummary>>> Handle(
        ListDivisions query,
        CancellationToken cancellationToken
    )
    {
        if (!await divisions.HasCountryAsync(query.Country, cancellationToken))
            return CountryErrors.NotFound(query.Country);

        DivisionFilter filter = new(
            query.Country,
            string.IsNullOrWhiteSpace(query.Kind) ? null : query.Kind.Trim().ToLowerInvariant(),
            query.Parent,
            string.IsNullOrWhiteSpace(query.Search) ? null : SearchText.Fold(query.Search)
        );

        // A filter that names something the country does not have is told as that, by its parameter: an empty
        // list would say "nothing matches" to a caller that mistyped a code.
        if (filter.Kind is { } kind && !await divisions.HasKindAsync(query.Country, kind, cancellationToken))
            return DivisionErrors.KindNotFound("kind");

        if (filter.Parent is { } parent && !await divisions.HasDivisionAsync(query.Country, parent, cancellationToken))
            return DivisionErrors.NotFoundAs("parent");

        var total = await divisions.CountAsync(filter, cancellationToken);
        if (query.Page.Skip >= total)
            return OffsetPage.From<DivisionSummary>([], query.Page, total);

        var fetched = await divisions.ListAsync(filter, query.Page.Skip, query.Page.PageSize, cancellationToken);
        return OffsetPage.From(fetched, query.Page, total);
    }
}
