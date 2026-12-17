namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>
/// The time zone of every division of a country: its own, or the one of the nearest level above that names one, or
/// the country's default. A locality takes its own, or the one of the division it is in.
/// </summary>
internal static class TimeZones
{
    public static IReadOnlyDictionary<string, string> Of(
        string code,
        CountryFile country,
        IReadOnlyList<DivisionLine> lines
    )
    {
        var byCode = lines.ToDictionary(line => line.Code, StringComparer.Ordinal);
        Dictionary<string, string> zones = new(StringComparer.Ordinal);
        foreach (var line in lines)
            zones[line.Code] = Find(code, country, byCode, line);

        return zones;
    }

    private static string Find(
        string code,
        CountryFile country,
        Dictionary<string, DivisionLine> byCode,
        DivisionLine line
    )
    {
        // A hierarchy is never deeper than the levels its country names; past that, the file holds a circle. The
        // climb goes on to the top even once a zone is found: whoever reads the rows climbs them too.
        var above = line;
        string? nearest = null;
        for (var level = 0; level <= country.DivisionKinds.Count; level++)
        {
            nearest ??= above.TimeZone;
            if (above.Parent is null)
                return nearest ?? country.TimeZones[0];

            above = byCode[above.Parent];
        }

        throw new CatalogueFileException(
            $"divisions/{code}.tsv",
            $"{line.Code} hangs from itself, or deeper than the levels of its country."
        );
    }
}
