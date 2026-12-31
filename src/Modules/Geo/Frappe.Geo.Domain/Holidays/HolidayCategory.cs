using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Holidays;

/// <summary>
/// A kind of holiday of one country, and whether the law gives the day off. Mother's Day is listed, and is not a day
/// off.
/// </summary>
internal sealed class HolidayCategory
{
    private HolidayCategory(CountryCode country, string code, LocalizedText name, bool isDayOff, bool isCommercial)
    {
        Country = country;
        Code = code;
        Name = name;
        IsDayOff = isDayOff;
        IsCommercial = isCommercial;
    }

    public CountryCode Country { get; }

    public string Code { get; }

    public LocalizedText Name { get; private set; }

    public bool IsDayOff { get; private set; }

    /// <summary>
    /// Whether it is a day that people buy, as Mother's Day: a business may want other hours, though nobody has it off.
    /// </summary>
    public bool IsCommercial { get; private set; }

    /// <summary>No longer named by its country's file. It is never deleted: a holiday may still be of it.</summary>
    public bool IsRetired { get; private set; }

    public static HolidayCategory List(
        CountryCode country,
        string code,
        LocalizedText name,
        bool isDayOff,
        bool isCommercial
    ) => new(country, code, name, isDayOff, isCommercial);

    public void Describe(LocalizedText name, bool isDayOff, bool isCommercial)
    {
        Name = name;
        IsDayOff = isDayOff;
        IsCommercial = isCommercial;
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
