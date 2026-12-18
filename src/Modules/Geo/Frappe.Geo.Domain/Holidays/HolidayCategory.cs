using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>
/// A kind of holiday of one country, and whether the law gives the day off. Mother's Day is listed, and is not a day
/// off.
/// </summary>
internal sealed class HolidayCategory
{
    private HolidayCategory(CountryCode country, string code, LocalizedText name, bool isDayOff)
    {
        Country = country;
        Code = code;
        Name = name;
        IsDayOff = isDayOff;
    }

    public CountryCode Country { get; }

    public string Code { get; }

    public LocalizedText Name { get; private set; }

    public bool IsDayOff { get; private set; }

    /// <summary>No longer named by its country's file. It is never deleted: a holiday may still be of it.</summary>
    public bool IsRetired { get; private set; }

    public static HolidayCategory List(CountryCode country, string code, LocalizedText name, bool isDayOff) =>
        new(country, code, name, isDayOff);

    public void Describe(LocalizedText name, bool isDayOff)
    {
        Name = name;
        IsDayOff = isDayOff;
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
