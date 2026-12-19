using System.ComponentModel.DataAnnotations;

namespace Frappe.Geo.Infrastructure.Addresses;

/// <summary>
/// An address a key or an address travels to is reached over TLS: configuration decides where they go, so it may
/// not send them in the clear.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class HttpsAttribute : ValidationAttribute
{
    public HttpsAttribute()
        : base("The address must start with https://.") { }

    public override bool IsValid(object? value) =>
        value is null
        || (
            value is Uri { IsAbsoluteUri: true } address
            && string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
        );
}
