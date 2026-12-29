using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Frappe.Geo.Infrastructure.Persistence.Catalogue;

namespace Frappe.Geo.UnitTests.Catalogue;

/// <summary>Whoever writes a file as the guide next to the catalogue says writes one that is read.</summary>
public sealed partial class CatalogueGuideTests
{
    [Test]
    [Arguments("Its divisions", "divisions/ZZ.tsv")]
    [Arguments("Its localities", "localities/ZZ.tsv")]
    public async Task ColumnsTheGuideNames_AreTheOnesThatAreRead(string section, string file)
    {
        var guide = await File.ReadAllTextAsync(GuidePath());
        var start = guide.IndexOf($"## {section}\n", StringComparison.Ordinal);
        var named = Columns().Match(guide, start).Groups["names"].Value;
        var header = string.Join('\t', Name().Matches(named).Select(name => name.Groups["name"].Value));
        Dictionary<string, string> files = new(StringComparer.Ordinal)
        {
            ["currencies.json"] = """{ "USD": { "decimals": 2, "name": { "en": "US dollar" } } }""",
            ["languages.json"] =
                """{ "en": { "ownName": "English", "direction": "ltr", "name": { "en": "English" } } }""",
            ["countries/ZZ.json"] = """
                {
                  "name": { "en": "Zedland" }, "currencies": ["USD"], "timeZones": ["Etc/UTC"],
                  "divisionKinds": [{ "code": "region", "name": { "en": "Region" } }]
                }
                """,
            [file] = header + "\n",
        };

        var read = async () => await new CatalogueReader([new Texts(files)]).ReadAsync(CancellationToken.None);

        await Assert.That(read).ThrowsNothing();
    }

    private static string GuidePath([CallerFilePath] string here = "") =>
        Path.Combine(
            Path.GetDirectoryName(here)!,
            "../../../../../src/Modules/Geo/Frappe.Geo.Infrastructure/Persistence/Data/README.md"
        );

    [GeneratedRegex(@"Tab-separated, with a header: (?<names>[^.]+)\.", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Columns();

    [GeneratedRegex("`(?<name>[^`]+)`", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Name();

    private sealed class Texts(Dictionary<string, string> files) : ICatalogueFiles
    {
        public IReadOnlyCollection<string> Names => files.Keys;

        public Stream Open(string name) => new MemoryStream(Encoding.UTF8.GetBytes(files[name]));
    }
}
