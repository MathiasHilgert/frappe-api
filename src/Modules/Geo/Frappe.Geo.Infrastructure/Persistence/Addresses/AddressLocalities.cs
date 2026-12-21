using Frappe.Geo.Application.Localities.ListLocalities;
using Frappe.Geo.Application.Ports;
using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Frappe.Geo.Infrastructure.Persistence.Divisions;
using Frappe.Geo.Infrastructure.Persistence.Localities;
using Frappe.Platform.Application.Abstractions.Localization;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Addresses;

internal sealed class AddressLocalities(GeoDbContext context, ICurrentLocale current) : IAddressLocalities
{
    /// <summary>More same-named localities than this is not a match to walk: the answer is none.</summary>
    private const int MostCandidates = 50;

    /// <summary>No country has this many levels: a climb that goes further is a loop in the data.</summary>
    private const int DeepestLevel = 16;

    public Task<bool> HasCountryAsync(CountryCode country, CancellationToken cancellationToken) =>
        context.Countries.AsNoTracking().AnyAsync(one => one.Id == country, cancellationToken);

    public async Task<LocalitySummary?> FindAsync(
        CountryCode country,
        string? code,
        string? name,
        string? region,
        CancellationToken cancellationToken
    )
    {
        if (await CodeAsync(country, code, name, region, cancellationToken) is not { } found)
            return null;

        var listed = await LocalityPlaces.SummariesAsync(
            context,
            await KindNames.ReadAsync(context, current, country, cancellationToken),
            context.Localities.AsNoTracking().Where(locality => locality.Id == found),
            cancellationToken
        );
        return listed.Count == 1 ? listed[0] : null;
    }

    private async Task<LocalityCode?> CodeAsync(
        CountryCode country,
        string? code,
        string? name,
        string? region,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(code))
        {
            var official = LocalityCode.From($"{country.Value}-{code}");
            var exists = await context
                .Localities.AsNoTracking()
                .AnyAsync(
                    locality => locality.Id == official && locality.Country == country && !locality.IsRetired,
                    cancellationToken
                );
            if (exists)
                return official;
        }

        if (string.IsNullOrWhiteSpace(name))
            return null;

        var folded = SearchText.Fold(name);
        var candidates = await context
            .Localities.AsNoTracking()
            .Where(locality => locality.Country == country && !locality.IsRetired && locality.SearchName == folded)
            .OrderBy(locality => locality.Id)
            .Select(locality => new Candidate(locality.Id, locality.Division, locality.PartOf))
            .Take(MostCandidates + 1)
            .ToListAsync(cancellationToken);
        if (candidates.Count is 0 or > MostCandidates)
            return null;

        var named = string.IsNullOrWhiteSpace(region)
            ? candidates
            : await InsideAsync(candidates, SearchText.Fold(region), cancellationToken);

        // A piece of a locality often has the name of its whole. When both answer to the name, the whole is meant.
        var answering = named.Select(one => one.Locality).ToHashSet();
        LocalityCode[] wholes =
        [
            .. named
                .Where(one => one.PartOf is not { } whole || !answering.Contains(whole))
                .Select(one => one.Locality),
        ];
        return wholes.Length == 1 ? wholes[0] : null;
    }

    /// <summary>
    /// The candidates that have a division of that name above them. It climbs every candidate one level per query,
    /// and ends where none has a level left: how deep a country goes is data.
    /// </summary>
    private async Task<List<Candidate>> InsideAsync(
        List<Candidate> candidates,
        string region,
        CancellationToken cancellationToken
    )
    {
        List<Candidate> inside = [];
        var climbing = candidates;
        for (var level = 0; climbing.Count > 0 && level < DeepestLevel; level++)
        {
            DivisionCode[] wanted = [.. climbing.Select(one => one.Division).Distinct()];

            var above = await context
                .Divisions.AsNoTracking()
                .Where(division => wanted.Contains(division.Id))
                .Select(division => new
                {
                    division.Id,
                    division.SearchName,
                    division.Parent,
                })
                .ToDictionaryAsync(division => division.Id, cancellationToken);
            List<Candidate> next = [];
            foreach (var candidate in climbing)
            {
                if (!above.TryGetValue(candidate.Division, out var division))
                    continue;

                if (string.Equals(division.SearchName, region, StringComparison.Ordinal))
                    inside.Add(candidate);
                else if (division.Parent is { } parent)
                    next.Add(candidate with { Division = parent });
            }

            climbing = next;
        }

        return inside;
    }

    private sealed record Candidate(LocalityCode Locality, DivisionCode Division, LocalityCode? PartOf);
}
