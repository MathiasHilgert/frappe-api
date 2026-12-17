namespace Frappe.Geo.Domain.Countries;

/// <summary>A time zone a country uses, by its IANA name. One of them is what the country uses by default.</summary>
internal sealed class CountryTimeZone
{
    private CountryTimeZone(CountryCode country, string zone, bool isDefault)
    {
        Country = country;
        Zone = zone;
        IsDefault = isDefault;
    }

    public CountryCode Country { get; }

    public string Zone { get; }

    public bool IsDefault { get; private set; }

    public static CountryTimeZone List(CountryCode country, string zone, bool isDefault) =>
        new(country, zone, isDefault);

    public void Describe(bool isDefault) => IsDefault = isDefault;
}
