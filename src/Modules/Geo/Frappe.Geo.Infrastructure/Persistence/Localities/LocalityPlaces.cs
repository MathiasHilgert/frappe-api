using Frappe.Geo.Application.Localities;
using Frappe.Geo.Application.Localities.ListLocalities;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Frappe.Geo.Infrastructure.Persistence.Divisions;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Localities;

/// <summary>
/// The places some localities name, by name: the divisions they are in, the ones that govern them and the
/// localities they are pieces of. Read for all of them at once, so a list costs no more than one of them.
/// </summary>
internal sealed class LocalityPlaces
{
    private readonly Dictionary<LocalityCode, string> _wholes;

    private LocalityPlaces(DivisionChains divisions, Dictionary<LocalityCode, string> wholes)
    {
        Divisions = divisions;
        _wholes = wholes;
    }

    public DivisionChains Divisions { get; }

    public static async Task<LocalityPlaces> ReadAsync(
        GeoDbContext context,
        Locale locale,
        IReadOnlyCollection<Named> named,
        CancellationToken cancellationToken
    )
    {
        var divisions = await DivisionChains.ReadAsync(
            context,
            locale,
            named
                .Select(one => one.Division)
                .Concat(named.Where(one => one.Government is not null).Select(one => one.Government!.Value)),
            cancellationToken
        );
        LocalityCode[] pieces =
        [
            .. named.Where(one => one.PartOf is not null).Select(one => one.PartOf!.Value).Distinct(),
        ];
        var wholes =
            pieces.Length == 0
                ? []
                : await context
                    .Localities.AsNoTracking()
                    .Where(locality => pieces.Contains(locality.Id))
                    .ToDictionaryAsync(locality => locality.Id, locality => locality.Name, cancellationToken);
        return new(divisions, wholes);
    }

    /// <summary>
    /// Those localities, in their order, each with what it names by name: what a list of them shows.
    /// </summary>
    public static async Task<IReadOnlyList<LocalitySummary>> SummariesAsync(
        GeoDbContext context,
        Locale locale,
        IQueryable<Locality> localities,
        CancellationToken cancellationToken
    )
    {
        var rows = await localities
            .Select(locality => new
            {
                locality.Id,
                locality.Name,
                locality.Division,
                locality.Government,
                locality.PartOf,
            })
            .ToListAsync(cancellationToken);
        var places = await ReadAsync(
            context,
            locale,
            [.. rows.Select(locality => new Named(locality.Division, locality.Government, locality.PartOf))],
            cancellationToken
        );
        return
        [
            .. rows.Select(locality => new LocalitySummary(
                locality.Id.Value,
                locality.Name,
                places.Divisions.Find(locality.Division)!,
                places.Divisions.From(locality.Division),
                places.Divisions.Find(locality.Government),
                places.Whole(locality.PartOf)
            )),
        ];
    }

    /// <summary>The locality another one is a piece of, by name, when it is a piece.</summary>
    public LocalityReference? Whole(LocalityCode? code) =>
        code is { } whole && _wholes.TryGetValue(whole, out var name) ? new(whole.Value, name) : null;

    /// <summary>What one locality names.</summary>
    internal sealed record Named(DivisionCode Division, DivisionCode? Government, LocalityCode? PartOf);
}
