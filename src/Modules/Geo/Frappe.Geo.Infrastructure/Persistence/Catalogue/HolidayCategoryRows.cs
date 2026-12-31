using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>
/// The categories of each country's holidays file. One that leaves its file is retired, never deleted: a holiday
/// may still be of it.
/// </summary>
internal static class HolidayCategoryRows
{
    public static async Task LoadAsync(
        GeoDbContext context,
        CatalogueContent content,
        CancellationToken cancellationToken
    )
    {
        var stored = await context.HolidayCategories.ToDictionaryAsync(
            category => (Country: category.Country.Value, category.Code),
            cancellationToken
        );
        foreach (var (code, file) in content.Holidays)
        {
            foreach (var (category, entry) in file.Categories)
            {
                var name = LocalizedText.Create(entry.Name).Value;
                if (stored.Remove((code, category), out var row))
                    row.Describe(name, entry.DayOff, entry.Commercial);
                else
                    context.HolidayCategories.Add(
                        HolidayCategory.List(new CountryCode(code), category, name, entry.DayOff, entry.Commercial)
                    );
            }
        }

        foreach (var gone in stored.Values)
            gone.Retire();
    }
}
