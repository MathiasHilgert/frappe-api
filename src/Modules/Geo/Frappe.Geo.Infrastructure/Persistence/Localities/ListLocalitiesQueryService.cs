using Frappe.Geo.Application.Localities.ListLocalities;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Localities;

/// <summary>
/// An offset query: the database reads and drops every row before the page. The code breaks ties: without it, two
/// places of the same name could change places between two pages.
/// </summary>
internal sealed class ListLocalitiesQueryService(GeoDbContext context) : IListLocalitiesQueryService
{
    private (LocalityFilter Filter, List<DivisionCode> Held)? _walked;

    public Task<bool> HasCountryAsync(CountryCode country, CancellationToken cancellationToken) =>
        context.Countries.AsNoTracking().AnyAsync(one => one.Id == country, cancellationToken);

    public Task<bool> HasDivisionAsync(
        CountryCode country,
        DivisionCode division,
        CancellationToken cancellationToken
    ) =>
        context
            .Divisions.AsNoTracking()
            .AnyAsync(one => one.Id == division && one.Country == country, cancellationToken);

    public async Task<IReadOnlyList<LocalitySummary>> ListAsync(
        LocalityFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken
    )
    {
        var page = await Matching(filter, await HeldAsync(filter, cancellationToken))
            .OrderBy(locality => locality.Name)
            .ThenBy(locality => locality.Id)
            .Skip(skip)
            .Take(take)
            .Select(locality => new
            {
                locality.Id,
                locality.Name,
                locality.Division,
                locality.Government,
                locality.PartOf,
            })
            .ToListAsync(cancellationToken);

        // What each one names comes with it by name, read for the whole page at once.
        var places = await LocalityPlaces.ReadAsync(
            context,
            [
                .. page.Select(locality => new LocalityPlaces.Named(
                    locality.Division,
                    locality.Government,
                    locality.PartOf
                )),
            ],
            cancellationToken
        );
        return
        [
            .. page.Select(locality => new LocalitySummary(
                locality.Id.Value,
                locality.Name,
                places.Divisions.Find(locality.Division)!,
                places.Divisions.From(locality.Division),
                places.Divisions.Find(locality.Government),
                places.Whole(locality.PartOf)
            )),
        ];
    }

    public async Task<long> CountAsync(LocalityFilter filter, CancellationToken cancellationToken) =>
        await Matching(filter, await HeldAsync(filter, cancellationToken)).LongCountAsync(cancellationToken);

    /// <summary>The one place to filter, so the total always counts what the pages show.</summary>
    private IQueryable<Locality> Matching(LocalityFilter filter, List<DivisionCode>? held)
    {
        var matching = context
            .Localities.AsNoTracking()
            .Where(locality => locality.Country == filter.Country && !locality.IsRetired);
        if (held is not null)
            matching = matching.Where(locality =>
                held.Contains(locality.Division)
                || (locality.Government != null && held.Contains(locality.Government.Value))
            );

        if (filter.FoldedText is not null)
            matching = matching.Where(locality => locality.SearchName.Contains(filter.FoldedText));

        return matching;
    }

    /// <summary>
    /// The divisions a filter holds, walked once per request and scope: the page and its total are asked one after
    /// the other with the same filter, and the catalogue does not change while a host runs.
    /// </summary>
    private async Task<List<DivisionCode>?> HeldAsync(LocalityFilter filter, CancellationToken cancellationToken)
    {
        if (filter.Division is not { } division)
            return null;

        if (_walked is { } walked && walked.Filter == filter)
            return walked.Held;

        var held = await WithAllBelowAsync(filter.Country, division, cancellationToken);
        _walked = (filter, held);
        return held;
    }

    /// <summary>
    /// The division and every division below it, one query per level. How deep a country goes is data, so nothing
    /// here counts levels: the walk ends where a level has nothing new below it.
    /// </summary>
    private async Task<List<DivisionCode>> WithAllBelowAsync(
        CountryCode country,
        DivisionCode division,
        CancellationToken cancellationToken
    )
    {
        List<DivisionCode> held = [division];
        var level = held;
        while (level.Count > 0)
        {
            var above = level;
            var below = await context
                .Divisions.AsNoTracking()
                .Where(one => one.Country == country && one.Parent != null && above.Contains(one.Parent.Value))
                .Select(one => one.Id)
                .ToListAsync(cancellationToken);
            level = [.. below.Except(held)];
            held.AddRange(level);
        }

        return held;
    }
}
