using Frappe.Geo.Application.Places;
using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions.Localization;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Divisions;

/// <summary>The levels a country divides itself in, retired ones included, each with its name for the request.</summary>
internal sealed class KindNames
{
    private readonly Dictionary<string, PlaceKind> _known;

    private KindNames(Dictionary<string, PlaceKind> known) => _known = known;

    public static async Task<KindNames> ReadAsync(
        GeoDbContext context,
        ICurrentLocale current,
        CountryCode country,
        CancellationToken cancellationToken
    )
    {
        var kinds = await context
            .DivisionKinds.AsNoTracking()
            .Where(kind => kind.Country == country)
            .Select(kind => new { kind.Code, kind.Name })
            .ToListAsync(cancellationToken);
        return new(
            kinds.ToDictionary(
                kind => kind.Code,
                kind => new PlaceKind(kind.Code, kind.Name.For(current.Locale)),
                StringComparer.Ordinal
            )
        );
    }

    /// <summary>That level. The database holds no division of a level its country does not have.</summary>
    public PlaceKind Of(string code) => _known[code];
}
