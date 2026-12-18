using System.ComponentModel.DataAnnotations;

namespace Frappe.Geo.Infrastructure.Addresses;

/// <summary>Which address providers each country uses.</summary>
internal sealed class AddressOptions
{
    public const string Section = "Geo:Addresses";

    /// <summary>
    /// The providers of each country, by name, in the order they are tried. A country with none has no address
    /// service; a provider that is not ready, such as one that needs a key and has none, is skipped.
    /// </summary>
    [Required]
    [ProviderChains]
    public Dictionary<string, string[]> Providers { get; init; } = new(StringComparer.Ordinal);
}
