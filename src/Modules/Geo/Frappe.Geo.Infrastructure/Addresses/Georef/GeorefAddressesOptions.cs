using System.ComponentModel.DataAnnotations;

namespace Frappe.Geo.Infrastructure.Addresses.Georef;

/// <summary>How Georef is reached. It needs no key.</summary>
internal sealed class GeorefAddressesOptions : AddressProviderOptions
{
    public const string Section = "Geo:Addresses:Georef";

    /// <summary>
    /// The most calls of one operation in a day. The service is free and states no quota; the cap keeps the platform
    /// a polite client and bounds what anyone can spend of it.
    /// </summary>
    [Range(0, int.MaxValue)]
    public int DailyCap { get; init; } = 20_000;

    /// <summary>The most suggestions asked for.</summary>
    [Range(1, 20)]
    public int MostSuggestions { get; init; } = 5;
}
