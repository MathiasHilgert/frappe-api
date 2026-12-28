using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>
/// The site of a business, as an address the public opens. Whoever writes <c>laesquina.com</c> means
/// <c>https://laesquina.com</c>.
/// </summary>
internal sealed record Website : IValueObject<string>
{
    public const int MaxLength = 200;
    public const string InvalidCode = "businesses.website.invalid";

    private Website(string value) => Value = value;

    public string Value { get; }

    public static Result<Website> Create(string? value)
    {
        var text = value?.Trim() ?? string.Empty;
        var address = text.Contains("://", StringComparison.Ordinal) ? text : $"https://{text}";
        return address.Length <= MaxLength && IsOfASite(address)
            ? new Website(address)
            : Error.Validation(InvalidCode, "It is not the address of a site, such as https://laesquina.com.");
    }

    public static Website FromStorage(string value) => new(value);

    /// <summary>
    /// A name with a dot, over the web. What is written before an <c>@</c> looks like the site and is not where it goes,
    /// what nobody sees hides where that is, and no address has quotes or angles: they end the link of a page.
    /// </summary>
    private static bool IsOfASite(string address) =>
        WrittenText.IsAddress(address)
        && !address.AsSpan().ContainsAny("\\\"<>")
        && Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Scheme is "https" or "http"
        && uri.UserInfo.Length == 0
        && uri.HostNameType == UriHostNameType.Dns
        && uri.IdnHost.Split('.') is { Length: > 1 } labels
        && labels.All(label => label.Length > 0);
}
