using System.Text;
using Frappe.Geo.Infrastructure.Persistence.Catalogue;
using Frappe.Platform.Domain;

namespace Frappe.Geo.UnitTests.Catalogue;

/// <summary>The reviewed files are read whole and checked against each other before a row is written.</summary>
public sealed class CatalogueReaderTests
{
    private const string Head = "code\tkind\tname\tparent\ttimeZone\n";
    private const string Places = "code\tname\tdivision\tgovernment\ttimeZone\tpartOf\tcentre\n";

    private const string Currencies = """{ "USD": { "decimals": 2, "name": { "en": "US dollar" } } }""";
    private const string Languages =
        """{ "en": { "ownName": "English", "direction": "ltr", "name": { "en": "English" } } }""";
    private const string Country = """
        {
          "name": { "en": "Zedland" }, "currencies": ["USD"], "timeZones": ["Etc/UTC"],
          "divisionKinds": [{ "code": "region", "name": { "en": "Region" } }]
        }
        """;

    [Test]
    public async Task ShippedFiles_AreRead_AndAgreeWithEachOther()
    {
        var content = await new CatalogueReader([new EmbeddedCatalogueFiles()]).ReadAsync(CancellationToken.None);

        await Assert.That(content.Countries.Keys).IsEquivalentTo(["AR"]);
        await Assert.That(content.Currencies.Keys).IsEquivalentTo(["ARS", "BRL", "EUR", "USD"]);
        await Assert.That(content.Languages.Count).IsEqualTo(8);
        await Assert.That(content.Divisions["AR"].Count).IsEqualTo(2635);
        await Assert.That(content.Localities["AR"].Count).IsEqualTo(4029);
        await Assert.That(content.Countries["AR"].Currencies[0]).IsEqualTo("ARS");
    }

    /// <summary>
    /// A language with no name of its own is read in its general one, as Brazil in Portuguese, and never in another.
    /// </summary>
    [Test]
    public async Task EveryNameOfAHoliday_IsInEveryLanguageOfTheCatalogue()
    {
        var content = await new CatalogueReader([new EmbeddedCatalogueFiles()]).ReadAsync(CancellationToken.None);
        var languages = content.Languages.Keys.Select(tag => Locale.Create(tag).Value).ToArray();
        var named = content.Holidays.Values.SelectMany(file =>
            file.Rules.Select(rule => (What: rule.Key, rule.Name))
                .Concat(file.Categories.Select(category => (What: category.Key, category.Value.Name)))
                .Concat(file.Communities.Select(community => (What: community.Key, Name: community.Value)))
                .Concat(
                    (file.Reviewed ?? [])
                        .Where(day => day.Name is not null)
                        .Select(day => (What: day.Key, Name: day.Name!))
                )
        );

        var missing = named.SelectMany(one =>
            languages
                .Where(language => !IsSaidIn(one.Name, language))
                .Select(language => $"{one.What} in {language.Value}")
        );

        await Assert.That(missing).IsEmpty();
    }

    [Test]
    public async Task Line_MayLoseTheTabsThatEndIt()
    {
        var content = await ReadAsync(
            Good(
                "divisions/ZZ.tsv",
                "code\tkind\tname\tparent\ttimeZone\nZZ-1\tregion\tNorth\n\nZZ-2\tregion\tSouth\t\t\n"
            )
        );

        await Assert
            .That(content.Divisions["ZZ"])
            .IsEquivalentTo([
                new DivisionLine("ZZ-1", "region", "North", null, null),
                new DivisionLine("ZZ-2", "region", "South", null, null),
            ]);
    }

    [Test]
    public async Task Localities_AreReadFromTheirOwnFile_WithTheDivisionEachIsIn()
    {
        var content = await ReadAsync(
            new TextFiles(
                new(StringComparer.Ordinal)
                {
                    ["currencies.json"] = Currencies,
                    ["languages.json"] = Languages,
                    ["countries/ZZ.json"] = Country,
                    ["divisions/ZZ.tsv"] = Head + "ZZ-1\tregion\tNorth\nZZ-2\tregion\tSouth\n",
                    ["localities/ZZ.tsv"] =
                        Places + "ZZ-P\tPort\tZZ-1\n\nZZ-H\tHill\tZZ-1\tZZ-2\tEtc/UTC\nZZ-D\tDocks\tZZ-1\t\t\tZZ-P\n",
                }
            )
        );

        await Assert
            .That(content.Localities["ZZ"])
            .IsEquivalentTo([
                new LocalityLine("ZZ-P", "Port", "ZZ-1", null, null, null, null),
                new LocalityLine("ZZ-H", "Hill", "ZZ-1", "ZZ-2", "Etc/UTC", null, null),
                new LocalityLine("ZZ-D", "Docks", "ZZ-1", null, null, "ZZ-P", null),
            ]);
    }

    [Test]
    [Arguments("currencies.json", """{ "USD": { "decimals": 9, "name": { "en": "x" } } }""", "decimals out of range")]
    [Arguments(
        "currencies.json",
        """{ "EUR": { "decimals": 2, "name": { "en": "Euro" } } }""",
        "not in currencies.json"
    )]
    [Arguments("currencies.json", """{ "USD": { "decimals": 2, "name": {} } }""", "no valid name")]
    [Arguments("currencies.json", "{ nonsense", "currencies.json")]
    [Arguments(
        "languages.json",
        """{ "en": { "ownName": "English", "direction": "up", "name": { "en": "x" } } }""",
        "'ltr' or 'rtl'"
    )]
    [Arguments(
        "languages.json",
        """{ "en": { "ownName": " ", "direction": "ltr", "name": { "en": "x" } } }""",
        "no own name"
    )]
    [Arguments(
        "countries/ZZ.json",
        """{ "name": { "en": "Z" }, "currencies": ["USD"], "timeZones": [], "divisionKinds": [] }""",
        "at least one time zone"
    )]
    [Arguments(
        "countries/ZZ.json",
        """{ "name": { "en": "Z" }, "currencies": [], "timeZones": ["Etc/UTC"], "divisionKinds": [] }""",
        "at least one currency"
    )]
    [Arguments(
        "countries/ZZ.json",
        """{ "name": { "en": "Z" }, "currencies": ["USD", "USD"], "timeZones": ["Etc/UTC"], "divisionKinds": [] }""",
        "currency is listed twice"
    )]
    [Arguments("divisions/ZZ.tsv", Head + "ZZ-1\tregion\n", "does not have its columns")]
    [Arguments("divisions/ZZ.tsv", Head + "ZZ-1\tregion\tNorth\t\t\tEtc/UTC\n", "does not have its columns")]
    [Arguments("divisions/ZZ.tsv", Head + "ZZ-1\t\tNorth\n", "does not have its columns")]
    [Arguments("localities/ZZ.tsv", Places + "ZZ-P\tPort\n", "does not have its columns")]
    [Arguments("localities/ZZ.tsv", Places + "ZZ-P\tPort\tZZ-7\n", "unknown division")]
    [Arguments("localities/ZZ.tsv", "code\tname\nZZ-P\tPort\n", "must name the columns")]
    [Arguments("localities/ZZ.tsv", Places + "ZZ-P\tPort\tZZ-1\t\t\t\t1.5\n", "no point of the map")]
    [Arguments("localities/ZZ.tsv", Places + "ZZ-P\tPort\tZZ-1\t\t\t\t1.5,x\n", "no point of the map")]
    [Arguments("localities/ZZ.tsv", Places + "ZZ-P\tPort\tZZ-1\t\t\t\t91,10\n", "no point of the map")]
    [Arguments("localities/ZZ.tsv", Places + "ZZ-P\tPort\tZZ-1\t\t\t\t10,-181\n", "no point of the map")]
    [Arguments("localities/QQ.tsv", Places, "no file of that country")]
    [Arguments("divisions/ZZ.tsv", "kind\tcode\tname\nZZ-1\tregion\tNorth\n", "must name the columns")]
    [Arguments("divisions/QQ.tsv", Head, "no file of that country")]
    [Arguments("currencies.json", """{ "usd": { "decimals": 2, "name": { "en": "x" } } }""", "three capital letters")]
    [Arguments(
        "languages.json",
        """{ "not a tag!": { "ownName": "x", "direction": "ltr", "name": { "en": "x" } } }""",
        "BCP-47"
    )]
    [Arguments(
        "countries/ZZ.json",
        """{ "name": { "en": "Z" }, "currencies": ["USD"], "timeZones": ["Mars/Olympus"], "divisionKinds": [] }""",
        "not an IANA time zone"
    )]
    [Arguments(
        "countries/ZZ.json",
        """{ "name": { "en": "Z" }, "currencies": ["USD"], "timeZones": ["Etc/UTC"], "divisionKinds": [{ "code": "Region", "name": { "en": "R" } }] }""",
        "lower-case letters"
    )]
    [Arguments(
        "countries/zed.json",
        """{ "name": { "en": "Z" }, "currencies": ["USD"], "timeZones": ["Etc/UTC"], "divisionKinds": [] }""",
        "two capital letters"
    )]
    [Arguments("divisions/ZZ.tsv", Head + "ZZ-1 \tregion\tNorth\n", "has a blank in it")]
    [Arguments("localities/ZZ.tsv", Places + "ZZ-P \tPort\tZZ-1\n", "has a blank in it")]
    [Arguments(
        "divisions/ZZ.tsv",
        Head + "ZZ-1\tregion\tNorth\tZZ-2\nZZ-2\tregion\tSouth\tZZ-1\n",
        "go round in a circle"
    )]
    [Arguments(
        "languages.json",
        """{ "EN": { "ownName": "English", "direction": "ltr", "name": { "en": "English" } } }""",
        "BCP-47"
    )]
    [Arguments("notes.txt", "hello", "no such file")]
    [Arguments("countries/more/ZZ.json", Country, "no such file")]
    [Arguments("divisions/ZZ.txt", Head, "no such file")]
    [Arguments("holidays/ZZ.json", "{}", "are all needed")]
    [Arguments(
        "holidays/ZZ.json",
        """{ "officialTypes": {}, "categories": { "rest": null }, "communities": {}, "rules": [] }""",
        "rest has no content"
    )]
    [Arguments(
        "holidays/ZZ.json",
        """{ "officialTypes": {}, "categories": {}, "communities": {}, "rules": [{ "key": "x", "name": { "en": "X" }, "date": { "kind": "easter" } }] }""",
        "x has no category or no date"
    )]
    [Arguments(
        "holidays/ZZ.json",
        """{ "officialTypes": {}, "categories": {}, "communities": {}, "rules": [{ "key": "x", "name": { "en": "X" }, "category": "rest" }] }""",
        "x has no category or no date"
    )]
    public async Task FileThatCannotBeHeld_IsRefused_AndNamed(string file, string text, string says)
    {
        var failure = await Assert.That(async () => await ReadAsync(Good(file, text))).Throws<CatalogueFileException>();

        await Assert.That(failure!.Message).Contains(says);
    }

    [Test]
    [Arguments("ZZ-D\tDocks\tZZ-1\t\t\tZZ-P\n", "ZZ-D is a part of an unknown locality")]
    [Arguments("ZZ-P\tPort\tZZ-1\t\t\tZZ-P\n", "ZZ-P is a part of itself")]
    [Arguments(
        "ZZ-P\tPort\tZZ-1\nZZ-D\tDocks\tZZ-1\t\t\tZZ-P\nZZ-Q\tQuay\tZZ-1\t\t\tZZ-D\n",
        "ZZ-Q is a part of a locality that is a part itself"
    )]
    public async Task LocalityThatIsAPieceOfWhatIsNotAWhole_IsRefused_AndNamed(string places, string says)
    {
        var act = async () =>
            await ReadAsync(
                new TextFiles(
                    new(StringComparer.Ordinal)
                    {
                        ["currencies.json"] = Currencies,
                        ["languages.json"] = Languages,
                        ["countries/ZZ.json"] = Country,
                        ["divisions/ZZ.tsv"] = Head + "ZZ-1\tregion\tNorth\n",
                        ["localities/ZZ.tsv"] = Places + places,
                    }
                )
            );

        var failure = await Assert.That(act).Throws<CatalogueFileException>();
        await Assert.That(failure!.Message).Contains(says);
    }

    [Test]
    public async Task FileHeldByTwoPlaces_IsRefused()
    {
        var act = async () =>
            await new CatalogueReader([
                Good("currencies.json", Currencies),
                Good("currencies.json", Currencies),
            ]).ReadAsync(CancellationToken.None);

        var failure = await Assert.That(act).Throws<CatalogueFileException>();
        await Assert.That(failure!.Message).Contains("two places");
    }

    private static bool IsSaidIn(Dictionary<string, string> name, Locale language)
    {
        for (var tag = language; tag is not null; tag = tag.Parent)
        {
            if (name.TryGetValue(tag.Value, out var text) && !string.IsNullOrWhiteSpace(text))
                return true;
        }

        return false;
    }

    private static Task<CatalogueContent> ReadAsync(ICatalogueFiles files) =>
        new CatalogueReader([files]).ReadAsync(CancellationToken.None);

    /// <summary>A small catalogue that holds, with one file replaced or added.</summary>
    private static TextFiles Good(string file, string text)
    {
        Dictionary<string, string> files = new(StringComparer.Ordinal)
        {
            ["currencies.json"] = Currencies,
            ["languages.json"] = Languages,
            ["countries/ZZ.json"] = Country,
        };
        files[file] = text;
        return new(files);
    }

    private sealed class TextFiles(Dictionary<string, string> files) : ICatalogueFiles
    {
        public IReadOnlyCollection<string> Names => files.Keys;

        public Stream Open(string name) => new MemoryStream(Encoding.UTF8.GetBytes(files[name]));
    }
}
