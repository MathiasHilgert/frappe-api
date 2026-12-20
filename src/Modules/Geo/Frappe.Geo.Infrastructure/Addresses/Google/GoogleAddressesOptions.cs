using System.ComponentModel.DataAnnotations;

namespace Frappe.Geo.Infrastructure.Addresses.Google;

/// <summary>How Google is reached. The base address is the one of Places; the key is a secret, set by environment.</summary>
internal sealed class GoogleAddressesOptions : AddressProviderOptions
{
    public const string Section = "Geo:Addresses:Google";

    /// <summary>
    /// The API key. With none the provider is skipped, and the next one of the country answers. It travels in a
    /// header, so it holds no space and no line break: a secret read from a file often ends in one.
    /// </summary>
    [RegularExpression(@"^[\x21-\x7E]*$", ErrorMessage = "The key has a space, a line break or a letter no key has.")]
    public string? ApiKey { get; init; }

    /// <summary>The address of the Geocoding API, which turns a place id into an address.</summary>
    [Required]
    [Https]
    public Uri? GeocodingAddress { get; init; }

    /// <summary>
    /// The most calls of one operation in a day. Each has 10,000 free calls a month: 322 a day stays within them in
    /// a month of 31 days.
    /// </summary>
    [Range(0, int.MaxValue)]
    public int DailyCap { get; init; } = 322;
}
