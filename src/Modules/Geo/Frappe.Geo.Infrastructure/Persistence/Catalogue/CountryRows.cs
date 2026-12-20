using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Currencies;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>
/// The rows that hang from a country: its levels, its time zones and its currencies. A level that leaves the file is
/// retired, since a retired division may still be of it; a country whose file is gone keeps them. A zone or a currency only links, so one that leaves the file
/// of a country is deleted; a country whose file is gone keeps its last ones, so its code still answers whole.
/// </summary>
internal static class CountryRows
{
    public static async Task LoadAsync(
        GeoDbContext context,
        CatalogueContent content,
        CancellationToken cancellationToken
    )
    {
        var kinds = await context.DivisionKinds.ToDictionaryAsync(
            kind => (Country: kind.Country.Value, kind.Code),
            cancellationToken
        );
        var zones = await context.CountryTimeZones.ToDictionaryAsync(
            zone => (Country: zone.Country.Value, zone.Zone),
            cancellationToken
        );
        var currencies = await context.CountryCurrencies.ToDictionaryAsync(
            accepted => (Country: accepted.Country.Value, Currency: accepted.Currency.Value),
            cancellationToken
        );

        foreach (var (code, file) in content.Countries)
        {
            CountryCode country = new(code);
            foreach (var (kind, index) in file.DivisionKinds.Select((kind, index) => (kind, index)))
            {
                var name = LocalizedText.Create(kind.Name).Value;
                if (kinds.Remove((code, kind.Code), out var stored))
                    stored.Describe(name, index + 1);
                else
                    context.DivisionKinds.Add(DivisionKind.List(country, kind.Code, name, index + 1));
            }

            foreach (var (zone, index) in file.TimeZones.Select((zone, index) => (zone, index)))
            {
                if (zones.Remove((code, zone), out var stored))
                    stored.Describe(isDefault: index == 0);
                else
                    context.CountryTimeZones.Add(CountryTimeZone.List(country, zone, isDefault: index == 0));
            }

            foreach (var (currency, index) in file.Currencies.Select((currency, index) => (currency, index)))
            {
                if (currencies.Remove((code, currency), out var stored))
                    stored.Describe(isDefault: index == 0);
                else
                    context.CountryCurrencies.Add(
                        CountryCurrency.List(country, new CurrencyCode(currency), isDefault: index == 0)
                    );
            }
        }

        foreach (
            var gone in kinds.Where(kind => content.Countries.ContainsKey(kind.Key.Country)).Select(kind => kind.Value)
        )
            gone.Retire();

        context.CountryTimeZones.RemoveRange(
            zones.Where(zone => content.Countries.ContainsKey(zone.Key.Country)).Select(zone => zone.Value)
        );
        context.CountryCurrencies.RemoveRange(
            currencies.Where(accepted => content.Countries.ContainsKey(accepted.Key.Country)).Select(one => one.Value)
        );
    }
}
