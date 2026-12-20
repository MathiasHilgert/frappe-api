using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>A proxy, or a network of them, whose word on where a request comes from is believed.</summary>
internal static class TrustedProxy
{
    /// <summary>
    /// Reads one address as the network of that address alone, or a network in CIDR form. What is easy to write by
    /// mistake is refused: <c>010.0.0.7</c> reads as 8.0.0.7, <c>10</c> as 0.0.0.10, and <c>/0</c> trusts everybody.
    /// </summary>
    public static bool TryParse(string? value, out IPNetwork network)
    {
        network = default;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (TryParseAddress(value, out var address))
        {
            network = new IPNetwork(address, address.GetAddressBytes().Length * 8);
            return true;
        }

        // A network with bits set past its prefix is a typo, and trusting a guess at what was meant is not safe.
        return value.Split('/') is [var written, _]
            && TryParseAddress(written, out var start)
            && IPNetwork.TryParse(value, out network)
            && network.PrefixLength > 0
            && network.BaseAddress.Equals(start);
    }

    private static bool TryParseAddress(string value, [NotNullWhen(true)] out IPAddress? address) =>
        IPAddress.TryParse(value, out address)
        && (
            address.AddressFamily != AddressFamily.InterNetwork
            || string.Equals(address.ToString(), value, StringComparison.Ordinal)
        );
}
