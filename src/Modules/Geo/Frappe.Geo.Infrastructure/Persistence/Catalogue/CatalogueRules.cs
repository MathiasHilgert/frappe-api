using System.Diagnostics.CodeAnalysis;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>What the files must agree on among themselves before a row is written.</summary>
internal static class CatalogueRules
{
    /// <summary>The longest code and name the tables hold: a longer one is a fault of the file, said as one.</summary>
    /// <summary>No country has this many levels of divisions: a climb that goes further is a loop in the data.</summary>
    public const int DeepestLevel = 16;

    private const int LongestCode = 40;
    private const int LongestName = 200;

    private static readonly string[] Directions = ["ltr", "rtl"];

    public static void Check(CatalogueContent content)
    {
        foreach (var (code, currency) in content.Currencies)
        {
            Name("currencies.json", code, currency.Name);
            Require(
                code is { Length: 3 } && code.All(char.IsAsciiLetterUpper),
                "currencies.json",
                $"{code} is not three capital letters."
            );
            Require(currency.Decimals is >= 0 and <= 4, "currencies.json", $"{code} has decimals out of range.");
        }

        foreach (var (tag, language) in content.Languages)
        {
            Name("languages.json", tag, language.Name);
            // One language has one spelling: a tag in any other case would be listed as a second language.
            Require(
                Locale.TryCreate(tag, out var locale) && string.Equals(locale.Value, tag, StringComparison.Ordinal),
                "languages.json",
                $"{tag} is not a BCP-47 tag in its usual case, such as 'es' or 'es-AR'."
            );
            Require(
                Directions.Contains(language.Direction, StringComparer.Ordinal),
                "languages.json",
                $"{tag} is written 'ltr' or 'rtl'."
            );
            Require(!string.IsNullOrWhiteSpace(language.OwnName), "languages.json", $"{tag} has no own name.");
        }

        foreach (var (code, country) in content.Countries)
            Country(content, code, country);

        foreach (var code in content.Divisions.Keys)
        {
            Require(content.Countries.ContainsKey(code), $"divisions/{code}.tsv", "there is no file of that country.");
        }

        foreach (var code in content.Localities.Keys)
        {
            Require(content.Countries.ContainsKey(code), $"localities/{code}.tsv", "there is no file of that country.");
        }

        HolidayRules.Check(content);
    }

    public static void Name(string file, string code, Dictionary<string, string>? name) =>
        Require(name is not null && LocalizedText.Create(name).IsSuccess, file, $"{code} has no valid name.");

    public static void Require([DoesNotReturnIf(false)] bool holds, string file, string problem)
    {
        if (!holds)
            throw new CatalogueFileException(file, problem);
    }

    private static void Country(CatalogueContent content, string code, CountryFile country)
    {
        var file = $"countries/{code}.json";
        Require(code.Length == 2 && code.All(char.IsAsciiLetterUpper), file, "a country is two capital letters.");
        Name(file, code, country.Name);
        Require(country.TimeZones is { Count: > 0 }, file, "a country has at least one time zone.");
        Require(Distinct(country.TimeZones), file, "a time zone is listed twice.");
        foreach (var zone in country.TimeZones)
            Require(TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _), file, $"{zone} is not an IANA time zone.");
        Require(country.Currencies is { Count: > 0 }, file, "a country accepts at least one currency.");
        Require(Distinct(country.Currencies), file, "a currency is listed twice.");
        Require(country.Currencies.All(content.Currencies.ContainsKey), file, "a currency is not in currencies.json.");
        Require(country.DivisionKinds is not null, file, "the division levels are missing.");
        Require(Distinct([.. country.DivisionKinds.Select(kind => kind.Code)]), file, "a level is listed twice.");
        foreach (var kind in country.DivisionKinds)
        {
            Name(file, kind.Code, kind.Name);
            Require(
                kind.Code.Length > 0 && kind.Code.All(letter => char.IsAsciiLetterLower(letter) || letter == '-'),
                file,
                $"the level '{kind.Code}' is not written in lower-case letters."
            );
        }

        var divisions = Divisions(code, country, content.Divisions.GetValueOrDefault(code) ?? []);
        Localities(code, country, divisions, content.Localities.GetValueOrDefault(code) ?? []);
    }

    /// <summary>Checks the divisions and answers their codes, which a locality may name.</summary>
    private static HashSet<string> Divisions(string country, CountryFile file, IReadOnlyList<DivisionLine> lines)
    {
        var name = $"divisions/{country}.tsv";
        var kinds = file.DivisionKinds.Select(kind => kind.Code).ToHashSet(StringComparer.Ordinal);
        HashSet<string> codes = new(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            Place(name, country, file, line.Code, line.Name, line.TimeZone);
            Require(codes.Add(line.Code), name, $"{line.Code} is listed twice.");
            Require(kinds.Contains(line.Kind), name, $"{line.Code} is of a level its country does not name.");
            Require(
                !string.Equals(line.Parent, line.Code, StringComparison.Ordinal),
                name,
                $"{line.Code} hangs from itself."
            );
        }

        foreach (var line in lines)
            Require(line.Parent is null || codes.Contains(line.Parent), name, $"{line.Code} has an unknown parent.");

        // What is read back climbs as far as this and no further: a deeper chain would lose its top.
        var parents = lines.ToDictionary(line => line.Code, line => line.Parent, StringComparer.Ordinal);
        foreach (var line in lines)
        {
            var above = line.Parent;
            for (var level = 1; above is not null && level < DeepestLevel; level++)
                above = parents[above];

            Require(
                above is null,
                name,
                $"{line.Code} is more than {DeepestLevel} levels deep, or its parents go round in a circle."
            );
        }

        return codes;
    }

    private static void Localities(
        string country,
        CountryFile file,
        HashSet<string> divisions,
        IReadOnlyList<LocalityLine> lines
    )
    {
        var name = $"localities/{country}.tsv";
        HashSet<string> codes = new(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            Place(name, country, file, line.Code, line.Name, line.TimeZone);
            Require(codes.Add(line.Code), name, $"{line.Code} is listed twice.");

            Require(
                line.Centre is null || MapPoint.TryRead(line.Centre, out _),
                name,
                $"the centre of {line.Code} is no point of the map: it is a latitude, a comma and a longitude."
            );

            // A code is what another module stores: it must say by itself which of the two it is.
            Require(!divisions.Contains(line.Code), name, $"{line.Code} is the code of a division.");
            Require(divisions.Contains(line.Division), name, $"{line.Code} is in an unknown division.");
            Require(
                line.Government is null || divisions.Contains(line.Government),
                name,
                $"{line.Code} has an unknown government."
            );
        }

        // A whole is never a piece: whoever looks for the whole of a locality finds it in one step, and no chain
        // can close on itself.
        var pieces = lines
            .Where(line => line.PartOf is not null)
            .Select(line => line.Code)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var line in lines.Where(line => line.PartOf is not null))
        {
            Require(
                !string.Equals(line.PartOf, line.Code, StringComparison.Ordinal),
                name,
                $"{line.Code} is a part of itself."
            );
            Require(codes.Contains(line.PartOf!), name, $"{line.Code} is a part of an unknown locality.");
            Require(
                !pieces.Contains(line.PartOf!),
                name,
                $"{line.Code} is a part of a locality that is a part itself."
            );
        }
    }

    /// <summary>What a division and a locality share: a code of their country, a name and a listed time zone.</summary>
    private static void Place(string name, string country, CountryFile file, string code, string title, string? zone)
    {
        Require(
            code.StartsWith(country + "-", StringComparison.Ordinal)
                && code.Length > country.Length + 1
                && string.Equals(code, code.ToUpperInvariant(), StringComparison.Ordinal),
            name,
            $"{code} does not start with its country, or has lower-case letters."
        );
        // A code is asked for trimmed: one stored with a blank would be listed and never found.
        Require(!code.Any(char.IsWhiteSpace), name, $"'{code}' has a blank in it.");
        Require(code.Length <= LongestCode, name, $"{code} is longer than {LongestCode} characters.");
        Require(!string.IsNullOrWhiteSpace(title), name, $"{code} has no name.");
        Require(title.Length <= LongestName, name, $"the name of {code} is longer than {LongestName} characters.");
        Require(
            zone is null || file.TimeZones.Contains(zone, StringComparer.Ordinal),
            name,
            $"{code} is in a time zone its country does not list."
        );
    }

    private static bool Distinct(IReadOnlyList<string> values) =>
        values.Distinct(StringComparer.Ordinal).Count() == values.Count;
}
