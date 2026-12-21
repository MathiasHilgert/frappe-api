using Frappe.Geo.Application.Divisions.ListDivisions;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions.Localization;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Divisions;

/// <summary>
/// An offset query: the database reads and drops every row before the page. The code breaks ties: without it, two
/// places of the same name could change places between two pages.
/// </summary>
internal sealed class ListDivisionsQueryService(GeoDbContext context, ICurrentLocale current)
    : IListDivisionsQueryService
{
    public Task<bool> HasCountryAsync(CountryCode country, CancellationToken cancellationToken) =>
        context.Countries.AsNoTracking().AnyAsync(one => one.Id == country, cancellationToken);

    public Task<bool> HasKindAsync(CountryCode country, string kind, CancellationToken cancellationToken) =>
        context
            .DivisionKinds.AsNoTracking()
            .AnyAsync(one => one.Country == country && one.Code == kind, cancellationToken);

    public Task<bool> HasDivisionAsync(
        CountryCode country,
        DivisionCode division,
        CancellationToken cancellationToken
    ) =>
        context
            .Divisions.AsNoTracking()
            .AnyAsync(one => one.Id == division && one.Country == country, cancellationToken);

    public async Task<IReadOnlyList<DivisionSummary>> ListAsync(
        DivisionFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken
    )
    {
        var page = await (
            from division in Matching(filter)
            join kind in context.DivisionKinds.AsNoTracking()
                on new { division.Country, Code = division.Kind } equals new { kind.Country, kind.Code }
            orderby division.Name, division.Id
            select new
            {
                division.Id,
                division.Name,
                division.Kind,
                KindName = kind.Name,
                division.Parent,
            }
        )
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        // What holds each one comes with it, read for the whole page at once.
        var above = await DivisionChains.ReadAsync(
            context,
            current.Locale,
            page.Where(division => division.Parent is not null).Select(division => division.Parent!.Value),
            cancellationToken
        );
        return
        [
            .. page.Select(division => new DivisionSummary(
                division.Id.Value,
                division.Name,
                new(division.Kind, division.KindName.For(current.Locale)),
                above.Find(division.Parent),
                above.From(division.Parent)
            )),
        ];
    }

    public Task<long> CountAsync(DivisionFilter filter, CancellationToken cancellationToken) =>
        Matching(filter).LongCountAsync(cancellationToken);

    /// <summary>The one place to filter, so the total always counts what the pages show.</summary>
    private IQueryable<Division> Matching(DivisionFilter filter)
    {
        var matching = context
            .Divisions.AsNoTracking()
            .Where(division => division.Country == filter.Country && !division.IsRetired);
        if (filter.Kind is not null)
            matching = matching.Where(division => division.Kind == filter.Kind);
        if (filter.Parent is { } parent)
            matching = matching.Where(division => division.Parent == parent);
        if (filter.FoldedText is not null)
            matching = matching.Where(division => division.SearchName.Contains(filter.FoldedText));

        return matching;
    }
}
