using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Currencies;

/// <summary>A currency the platform accepts somewhere, with the decimals its amounts are written in.</summary>
internal sealed class Currency : Entity<CurrencyCode>
{
    private Currency(CurrencyCode id, LocalizedText name, int decimals, bool isRetired)
        : base(id)
    {
        Name = name;
        Decimals = decimals;
        IsRetired = isRetired;
    }

    public LocalizedText Name { get; private set; }

    public int Decimals { get; private set; }

    /// <summary>No longer offered. It is never deleted: whoever stored its code can still read its name.</summary>
    public bool IsRetired { get; private set; }

    public static Currency List(CurrencyCode code, LocalizedText name, int decimals) =>
        new(code, name, decimals, isRetired: false);

    public void Describe(LocalizedText name, int decimals)
    {
        Name = name;
        Decimals = decimals;
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
