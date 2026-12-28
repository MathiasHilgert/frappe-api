namespace Frappe.Media.Infrastructure;

/// <summary>What travels to these addresses opens files of the businesses.</summary>
internal static class SafeAddress
{
    public const string Rule = "The address must start with https://.";

    /// <summary>
    /// Whether nobody on the way reads what is sent. In the clear goes only what never leaves a machine or a private network:
    /// a name with no dots exists nowhere else.
    /// </summary>
    public static bool IsSafe(Uri? address) =>
        address is null
        || (
            address.IsAbsoluteUri
            && (
                string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
                || (
                    string.Equals(address.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
                    && (address.IsLoopback || IsPrivateName(address))
                )
            )
        );

    private static bool IsPrivateName(Uri address) =>
        address.HostNameType is UriHostNameType.Dns && !address.Host.Contains('.', StringComparison.Ordinal);
}
