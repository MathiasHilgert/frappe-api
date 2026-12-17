using Frappe.Geo.Domain.Currencies;

namespace Frappe.Geo.Domain.Countries;

/// <summary>A currency the platform accepts in a country. One of them is what the country uses by default.</summary>
internal sealed class CountryCurrency
{
    private CountryCurrency(CountryCode country, CurrencyCode currency, bool isDefault)
    {
        Country = country;
        Currency = currency;
        IsDefault = isDefault;
    }

    public CountryCode Country { get; }

    public CurrencyCode Currency { get; }

    public bool IsDefault { get; private set; }

    public static CountryCurrency List(CountryCode country, CurrencyCode currency, bool isDefault) =>
        new(country, currency, isDefault);

    public void Describe(bool isDefault) => IsDefault = isDefault;
}
