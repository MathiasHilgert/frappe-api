using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Countries;

/// <summary>
/// A level a country divides itself in: province, department. Each country names its own, so a level is a row and
/// never a type.
/// </summary>
internal sealed class DivisionKind
{
    private DivisionKind(CountryCode country, string code, LocalizedText name, int level, bool isRetired)
    {
        Country = country;
        Code = code;
        Name = name;
        Level = level;
        IsRetired = isRetired;
    }

    public CountryCode Country { get; }

    public string Code { get; }

    public LocalizedText Name { get; private set; }

    /// <summary>Its place from the widest level, which is 1, to the narrowest.</summary>
    public int Level { get; private set; }

    /// <summary>No longer named by its country. It is never deleted: a retired division may still be of it.</summary>
    public bool IsRetired { get; private set; }

    public static DivisionKind List(CountryCode country, string code, LocalizedText name, int level) =>
        new(country, code, name, level, isRetired: false);

    public void Describe(LocalizedText name, int level)
    {
        Name = name;
        Level = level;
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
