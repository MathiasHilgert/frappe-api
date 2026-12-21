using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Http;

namespace Frappe.Platform.Http;

/// <summary>Where a request comes from, for whoever counts what one place does.</summary>
public static class RequestOrigin
{
    /// <summary>
    /// The address, or its network. A network hands a subscriber a whole /64 of IPv6 addresses, so the /64 is the
    /// origin: a caller that took a new address for each request would be a new place each time.
    /// </summary>
    public static string Of(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var address = context.Connection.RemoteIpAddress;
        if (address is null)
            return string.Empty;

        if (address.IsIPv4MappedToIPv6)
            return address.MapToIPv4().ToString();

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return address.ToString();

        Span<byte> bytes = stackalloc byte[16];
        address.TryWriteBytes(bytes, out _);
        bytes[8..].Clear();
        return $"{new IPAddress(bytes)}/64";
    }
}
