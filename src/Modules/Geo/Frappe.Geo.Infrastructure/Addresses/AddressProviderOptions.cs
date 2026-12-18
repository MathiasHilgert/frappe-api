using System.ComponentModel.DataAnnotations;
using Frappe.Platform.Dependencies;

namespace Frappe.Geo.Infrastructure.Addresses;

/// <summary>What every address provider is configured with.</summary>
internal abstract class AddressProviderOptions : GatewayOptions
{
    /// <summary>The address of the provider, again, so it can be held to TLS: a key and an address travel to it.</summary>
    [Https]
    public Uri? Address => BaseAddress;

    /// <summary>
    /// How long one request waits for the provider before the next provider is tried. A provider is asked once, with
    /// no retry. Someone is typing: a late answer is worth nothing.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:00:30")]
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(3);
}
