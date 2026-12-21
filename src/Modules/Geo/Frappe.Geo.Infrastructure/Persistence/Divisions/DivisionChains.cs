using Frappe.Geo.Application.Places;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Infrastructure.Persistence.Catalogue;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Divisions;

/// <summary>
/// The divisions some places name and every division above those, read for all the places at once: one query per
/// level, whatever the number of places. How deep a country goes is data, so nothing here counts its levels.
/// </summary>
internal sealed class DivisionChains
{
    private const int DeepestLevel = CatalogueRules.DeepestLevel;

    private readonly Dictionary<DivisionCode, Link> _known;

    private readonly KindNames _kinds;

    private DivisionChains(Dictionary<DivisionCode, Link> known, KindNames kinds)
    {
        _known = known;
        _kinds = kinds;
    }

    public static async Task<DivisionChains> ReadAsync(
        GeoDbContext context,
        KindNames kinds,
        IEnumerable<DivisionCode> named,
        CancellationToken cancellationToken
    )
    {
        Dictionary<DivisionCode, Link> known = [];
        DivisionCode[] wanted = [.. named.Distinct()];
        for (var level = 0; wanted.Length > 0 && level < DeepestLevel; level++)
        {
            var asked = wanted;

            // A retired division is read too: whoever is under it still says where it was.
            var found = await context
                .Divisions.AsNoTracking()
                .Where(division => asked.Contains(division.Id))
                .Select(division => new Link(division.Id, division.Name, division.Kind, division.Parent))
                .ToListAsync(cancellationToken);
            foreach (var link in found)
                known[link.Code] = link;

            wanted =
            [
                .. found
                    .Where(link => link.Parent is not null)
                    .Select(link => link.Parent!.Value)
                    .Where(parent => !known.ContainsKey(parent))
                    .Distinct(),
            ];
        }

        return new(known, kinds);
    }

    /// <summary>That division by name, when one was named.</summary>
    public PlaceReference? Find(DivisionCode? code) =>
        code is { } named && _known.TryGetValue(named, out var link) ? Reference(link) : null;

    /// <summary>That division and every one above it, the nearest first.</summary>
    public IReadOnlyList<PlaceReference> From(DivisionCode? start)
    {
        List<PlaceReference> chain = [];
        var next = start;
        while (next is { } code && chain.Count < DeepestLevel && _known.TryGetValue(code, out var link))
        {
            chain.Add(Reference(link));
            next = link.Parent;
        }

        return chain;
    }

    private PlaceReference Reference(Link link) => new(link.Code.Value, link.Name, _kinds.Of(link.Kind));

    private sealed record Link(DivisionCode Code, string Name, string Kind, DivisionCode? Parent);
}
