using Frappe.Geo.Infrastructure.Persistence.Catalogue;

namespace Frappe.Geo.IntegrationTests;

/// <summary>
/// The module with one more country, made of files alone: Zedland, which has holiday rules and no official file.
/// Nothing in the code has heard of it.
/// </summary>
public sealed class ZedlandApp : GeoApp
{
    private static readonly MadeUpFiles Files = new(
        new(StringComparer.Ordinal)
        {
            ["countries/ZZ.json"] = """
            {
              "name": { "en": "Zedland" },
              "currencies": ["USD"],
              "timeZones": ["Etc/GMT+3"],
              "divisionKinds": [{ "code": "region", "name": { "en": "Region" } }]
            }
            """,
            ["divisions/ZZ.tsv"] = "code\tkind\tname\tparent\ttimeZone\nZZ-1\tregion\tNorth\n",

            // Harbor is one town and a piece of it, and the piece has the shorter code. Twin is two towns.
            ["localities/ZZ.tsv"] =
                "code\tname\tdivision\tgovernment\ttimeZone\tpartOf\tcentre\n"
                + "ZZ-H\tHarbor\tZZ-1\t\t\tZZ-HARBOR-TOWN\n"
                + "ZZ-HARBOR-TOWN\tHarbor\tZZ-1\n"
                + "ZZ-T1\tTwin\tZZ-1\n"
                + "ZZ-T2\tTwin\tZZ-1\n"
                + "ZZ-T3\tTwin\tZZ-1\t\t\tZZ-T1\n",
            ["holidays/ZZ.json"] = """
            {
              "officialTypes": { "national": "rest" },
              "categories": {
                "rest": { "dayOff": true, "name": { "en": "Rest day" } },
                "shop": { "dayOff": false, "commercial": true, "name": { "en": "Shopping day" } }
              },
              "communities": {},
              "rules": [
                {
                  "key": "pi-day",
                  "name": { "en": "Pi Day" },
                  "category": "rest",
                  "date": { "kind": "fixed", "month": 3, "day": 14 },
                  "matches": ["pi"]
                },
                {
                  "key": "sale",
                  "name": { "en": "Sale" },
                  "category": "shop",
                  "date": { "kind": "nth-weekday", "month": 11, "week": -1, "weekday": "friday" }
                },
                {
                  "key": "north-day",
                  "name": { "en": "North Day" },
                  "category": "rest",
                  "division": "ZZ-1",
                  "date": { "kind": "fixed", "month": 6, "day": 2 },
                  "source": { "law": "Act 7 of the North", "url": "https://north.test/acts/7" }
                }
              ],
              "reviewed": [
                { "year": 2031, "key": "pi-day", "date": "2031-03-15" },
                {
                  "year": 2030,
                  "key": "north-fair",
                  "date": "2030-09-01",
                  "name": { "en": "North Fair" },
                  "category": "rest",
                  "division": "ZZ-1",
                  "source": { "law": "Decree 12 of the North", "url": "https://north.test/decrees/12" }
                }
              ]
            }
            """,
        }
    );

    /// <summary>Rewrites the holidays file, as a later release of the catalogue would.</summary>
    public static void RewriteHolidays(Func<string, string> change) =>
        Files.Set("holidays/ZZ.json", change(Files.Read("holidays/ZZ.json")));

    public override async Task InitializeAsync()
    {
        await StartAsync();
        await MigrateAsync(RuntimeRole, services => services.AddSingleton<ICatalogueFiles>(Files));
    }

    protected override void Configure(IServiceCollection services)
    {
        base.Configure(services);
        services.AddSingleton<ICatalogueFiles>(Files);
    }
}
