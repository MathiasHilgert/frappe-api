using Frappe.Geo.Application.Divisions;
using Frappe.Geo.Domain.Divisions;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Divisions;

/// <summary>
/// The divisions some places name and every division above those, read for all the places at once: one query per
/// level, whatever the number of places. How deep a country goes is data, so nothing here counts its levels.
/// </summary>
internal sealed class DivisionChains
{
    /// <summary>No country has this many levels: a climb that goes further is a loop in the data.</summary>
    private const int DeepestLevel = 16;

    private readonly Dictionary<DivisionCode, Link> _known;

    private DivisionChains(Dictionary<DivisionCode, Link> known) => _known = known;

    public static async Task<DivisionChains> ReadAsync(
        GeoDbContext context,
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

        return new(known);
    }

    /// <summary>That division by name, when one was named.</summary>
    public DivisionReference? Find(DivisionCode? code) =>
        code is { } named && _known.TryGetValue(named, out var link) ? Reference(link) : null;

    /// <summary>That division and every one above it, the nearest first.</summary>
    public IReadOnlyList<DivisionReference> From(DivisionCode? start)
    {
        List<DivisionReference> chain = [];
        var next = start;
        while (next is { } code && chain.Count < DeepestLevel && _known.TryGetValue(code, out var link))
        {
            chain.Add(Reference(link));
            next = link.Parent;
        }

        return chain;
    }

    private static DivisionReference Reference(Link link) => new(link.Code.Value, link.Name, link.Kind);

    private sealed record Link(DivisionCode Code, string Name, string Kind, DivisionCode? Parent);
}
