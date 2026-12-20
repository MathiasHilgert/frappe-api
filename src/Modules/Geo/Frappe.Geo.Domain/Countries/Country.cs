using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Countries;

/// <summary>A country the platform works in. Every business reads the same ones and none of them changes it.</summary>
internal sealed class Country : Entity<CountryCode>
{
    private Country(CountryCode id, LocalizedText name, bool isRetired)
        : base(id)
    {
        Name = name;
        IsRetired = isRetired;
    }

    public LocalizedText Name { get; private set; }

    /// <summary>No longer offered. It is never deleted: whoever stored its code can still read its name.</summary>
    public bool IsRetired { get; private set; }

    public static Country List(CountryCode code, LocalizedText name) => new(code, name, isRetired: false);

    public void Describe(LocalizedText name)
    {
        Name = name;
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
