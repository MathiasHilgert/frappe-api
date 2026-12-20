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
            ["holidays/ZZ.json"] = """
            {
              "officialTypes": { "national": "rest" },
              "categories": {
                "rest": { "dayOff": true, "name": { "en": "Rest day" } },
                "shop": { "dayOff": false, "name": { "en": "Shopping day" } }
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
                }
              ],
              "reviewed": [{ "year": 2031, "key": "pi-day", "date": "2031-03-15" }]
            }
            """,
        }
    );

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
