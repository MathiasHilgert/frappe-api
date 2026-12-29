using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Currencies;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Languages;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>
/// Brings the catalogue tables to what the reviewed files say. What other modules keep the code of is retired when
/// it leaves the files, never deleted; what only links two of those is deleted.
/// </summary>
internal sealed class CatalogueReferenceData(CatalogueReader reader) : IReferenceData<GeoDbContext>
{
    public async Task LoadAsync(GeoDbContext context, CancellationToken cancellationToken)
    {
        var content = await reader.ReadAsync(cancellationToken);
        await CurrenciesAsync(context, content, cancellationToken);
        await LanguagesAsync(context, content, cancellationToken);
        await CountriesAsync(context, content, cancellationToken);
        await CountryRows.LoadAsync(context, content, cancellationToken);
        await DivisionsAsync(context, content, cancellationToken);
        await LocalitiesAsync(context, content, cancellationToken);
        await HolidayCategoryRows.LoadAsync(context, content, cancellationToken);
    }

    private static LocalizedText Text(Dictionary<string, string> name) => LocalizedText.Create(name).Value;

    private static async Task CurrenciesAsync(
        GeoDbContext context,
        CatalogueContent content,
        CancellationToken cancellationToken
    )
    {
        var stored = await context.Currencies.ToDictionaryAsync(currency => currency.Id, cancellationToken);
        foreach (var (code, file) in content.Currencies)
        {
            if (stored.Remove(new(code), out var currency))
                currency.Describe(Text(file.Name), file.Decimals);
            else
                context.Currencies.Add(Currency.List(new(code), Text(file.Name), file.Decimals));
        }

        foreach (var gone in stored.Values)
            gone.Retire();
    }

    private static async Task LanguagesAsync(
        GeoDbContext context,
        CatalogueContent content,
        CancellationToken cancellationToken
    )
    {
        var stored = await context.Languages.ToDictionaryAsync(language => language.Id, cancellationToken);
        foreach (var (tag, file) in content.Languages)
        {
            var direction = string.Equals(file.Direction, "rtl", StringComparison.Ordinal)
                ? TextDirection.RightToLeft
                : TextDirection.LeftToRight;
            if (stored.Remove(new(tag), out var language))
                language.Describe(Text(file.Name), file.OwnName, direction);
            else
                context.Languages.Add(Language.List(new(tag), Text(file.Name), file.OwnName, direction));
        }

        foreach (var gone in stored.Values)
            gone.Retire();
    }

    private static async Task CountriesAsync(
        GeoDbContext context,
        CatalogueContent content,
        CancellationToken cancellationToken
    )
    {
        var stored = await context.Countries.ToDictionaryAsync(country => country.Id, cancellationToken);
        foreach (var (code, file) in content.Countries)
        {
            if (stored.Remove(new(code), out var country))
                country.Describe(Text(file.Name));
            else
                context.Countries.Add(Country.List(new(code), Text(file.Name)));
        }

        foreach (var gone in stored.Values)
            gone.Retire();
    }

    private static async Task DivisionsAsync(
        GeoDbContext context,
        CatalogueContent content,
        CancellationToken cancellationToken
    )
    {
        var stored = await context.Divisions.ToDictionaryAsync(division => division.Id, cancellationToken);

        // A code is never given again, even once it is retired: another module may still hold it, and it would start
        // to name something else.
        var localities = await context
            .Localities.AsNoTracking()
            .Select(locality => locality.Id)
            .ToHashSetAsync(cancellationToken);
        foreach (var (country, file) in content.Countries)
        {
            var lines = content.Divisions.GetValueOrDefault(country) ?? [];
            var zones = TimeZones.Of(country, file, lines);
            foreach (var line in lines)
            {
                CatalogueRules.Require(
                    !localities.Contains(new(line.Code)),
                    $"divisions/{country}.tsv",
                    $"{line.Code} was the code of a locality."
                );
                DivisionPlace place = new(
                    line.Kind,
                    line.Name,
                    line.Parent is null ? null : new DivisionCode(line.Parent),
                    zones[line.Code]
                );
                if (stored.Remove(new(line.Code), out var division))
                    division.Describe(place);
                else
                    context.Divisions.Add(Division.List(new(line.Code), new(country), place));
            }
        }

        foreach (var gone in stored.Values)
            gone.Retire();
    }

    private static async Task LocalitiesAsync(
        GeoDbContext context,
        CatalogueContent content,
        CancellationToken cancellationToken
    )
    {
        var stored = await context.Localities.ToDictionaryAsync(locality => locality.Id, cancellationToken);

        // Every division there is or was: the ones of the files were added a moment ago.
        var divisions = context.Divisions.Local.Select(division => division.Id).ToHashSet();
        foreach (var (country, file) in content.Countries)
        {
            var zones = TimeZones.Of(country, file, content.Divisions.GetValueOrDefault(country) ?? []);
            foreach (var line in content.Localities.GetValueOrDefault(country) ?? [])
            {
                CatalogueRules.Require(
                    !divisions.Contains(new(line.Code)),
                    $"localities/{country}.tsv",
                    $"{line.Code} was the code of a division."
                );
                LocalityPlace place = new(
                    line.Name,
                    new DivisionCode(line.Division),
                    line.Government is null ? null : new DivisionCode(line.Government),
                    line.TimeZone ?? zones[line.Division],
                    line.PartOf is null ? null : new LocalityCode(line.PartOf),
                    MapPoint.TryRead(line.Centre, out var centre) ? centre : null
                );
                if (stored.Remove(new(line.Code), out var locality))
                    locality.Describe(place);
                else
                    context.Localities.Add(Locality.List(new(line.Code), new(country), place));
            }
        }

        foreach (var gone in stored.Values)
            gone.Retire();
    }
}
