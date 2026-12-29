using System.Text;
using System.Text.Json;

namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>Reads the reviewed files from every place registered. Which countries exist is which files exist.</summary>
internal sealed class CatalogueReader(IEnumerable<ICatalogueFiles> places)
{
    private const string CurrenciesFile = "currencies.json";
    private const string LanguagesFile = "languages.json";
    private const string CountriesFolder = "countries/";
    private const string DivisionsFolder = "divisions/";
    private const string HolidaysFolder = "holidays/";
    private const string LocalitiesFolder = "localities/";
    private const string DivisionHeader = "code\tkind\tname\tparent\ttimeZone";
    private const string LocalityHeader = "code\tname\tdivision\tgovernment\ttimeZone\tpartOf\tcentre";

    /// <summary>The columns a line cannot go without: the ones before the first that may be empty.</summary>
    private const int Needed = 3;

    private const string NoSuchFile = "the catalogue has no such file.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<CatalogueContent> ReadAsync(CancellationToken cancellationToken)
    {
        var files = Files();
        Dictionary<string, CurrencyFile> currencies = new(StringComparer.Ordinal);
        Dictionary<string, LanguageFile> languages = new(StringComparer.Ordinal);
        Dictionary<string, CountryFile> countries = new(StringComparer.Ordinal);
        Dictionary<string, IReadOnlyList<DivisionLine>> divisions = new(StringComparer.Ordinal);
        Dictionary<string, IReadOnlyList<LocalityLine>> localities = new(StringComparer.Ordinal);
        Dictionary<string, HolidaysFile> holidays = new(StringComparer.Ordinal);

        foreach (var (name, place) in files.OrderBy(file => file.Key, StringComparer.Ordinal))
        {
            await using var file = place.Open(name);
            if (string.Equals(name, CurrenciesFile, StringComparison.Ordinal))
                currencies = await JsonAsync<Dictionary<string, CurrencyFile>>(name, file, cancellationToken);
            else if (string.Equals(name, LanguagesFile, StringComparison.Ordinal))
                languages = await JsonAsync<Dictionary<string, LanguageFile>>(name, file, cancellationToken);
            else if (name.StartsWith(CountriesFolder, StringComparison.Ordinal))
                countries[Country(name, CountriesFolder, ".json")] = await JsonAsync<CountryFile>(
                    name,
                    file,
                    cancellationToken
                );
            else if (name.StartsWith(DivisionsFolder, StringComparison.Ordinal))
                divisions[Country(name, DivisionsFolder, ".tsv")] =
                [
                    .. (await LinesAsync(name, file, DivisionHeader, cancellationToken)).Select(
                        columns => new DivisionLine(columns[0]!, columns[1]!, columns[2]!, columns[3], columns[4])
                    ),
                ];
            else if (name.StartsWith(LocalitiesFolder, StringComparison.Ordinal))
                localities[Country(name, LocalitiesFolder, ".tsv")] =
                [
                    .. (await LinesAsync(name, file, LocalityHeader, cancellationToken)).Select(
                        columns => new LocalityLine(
                            columns[0]!,
                            columns[1]!,
                            columns[2]!,
                            columns[3],
                            columns[4],
                            columns[5],
                            columns[6]
                        )
                    ),
                ];
            else if (name.StartsWith(HolidaysFolder, StringComparison.Ordinal))
                holidays[Country(name, HolidaysFolder, ".json")] = await JsonAsync<HolidaysFile>(
                    name,
                    file,
                    cancellationToken
                );
            else
                throw new CatalogueFileException(name, NoSuchFile);
        }

        CatalogueContent content = new(currencies, languages, countries, divisions, localities, holidays);
        CatalogueRules.Check(content);
        return content;
    }

    /// <summary>
    /// The country a file is of. A folder inside the folder, or another extension, is refused: two files would be of
    /// one country, and the last one read would silently win.
    /// </summary>
    private static string Country(string name, string folder, string extension)
    {
        var country = Path.GetFileNameWithoutExtension(name);
        return string.Equals(name, folder + country + extension, StringComparison.Ordinal)
            ? country
            : throw new CatalogueFileException(name, NoSuchFile);
    }

    private static async Task<T> JsonAsync<T>(string name, Stream file, CancellationToken cancellationToken)
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<T>(file, Json, cancellationToken)
                ?? throw new CatalogueFileException(name, "the file is empty.");
        }
        catch (JsonException unreadable)
        {
            throw new CatalogueFileException($"{name}: {unreadable.Message}", unreadable);
        }
    }

    /// <summary>The lines of a tab-separated file, each as wide as its header; an empty column is null.</summary>
    private static async Task<IReadOnlyList<string?[]>> LinesAsync(
        string name,
        Stream file,
        string header,
        CancellationToken cancellationToken
    )
    {
        using var reader = new StreamReader(file, Encoding.UTF8);
        var width = header.Split('\t').Length;
        List<string?[]> lines = [];

        // The first line names the columns, in the one order this reader knows.
        var first = await reader.ReadLineAsync(cancellationToken);
        if (!string.Equals(first?.TrimEnd('\t'), header, StringComparison.Ordinal))
            throw new CatalogueFileException(
                name,
                $"the first line must name the columns: {header.Replace('\t', ' ')}."
            );
        var number = 1;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            number++;
            if (line.Length == 0)
                continue;

            // An editor may drop the tabs that end a line, so the columns missing at the end are empty.
            var columns = line.Split('\t');
            if (columns.Length > width || columns.Length < Needed || columns.Take(Needed).Any(string.IsNullOrEmpty))
                throw new CatalogueFileException(name, $"line {number} does not have its columns.");

            lines.Add([.. Enumerable.Range(0, width).Select(index => At(columns, index))]);
        }

        return lines;
    }

    private static string? At(string[] columns, int index) =>
        index < columns.Length && columns[index].Length > 0 ? columns[index] : null;

    private Dictionary<string, ICatalogueFiles> Files()
    {
        Dictionary<string, ICatalogueFiles> files = new(StringComparer.Ordinal);
        foreach (var place in places)
        {
            foreach (var name in place.Names)
            {
                if (!files.TryAdd(name, place))
                    throw new CatalogueFileException(name, "two places hold this file.");
            }
        }

        return files;
    }
}
