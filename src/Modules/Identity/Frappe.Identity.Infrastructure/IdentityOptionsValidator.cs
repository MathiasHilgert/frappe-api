using Frappe.Identity.Domain.Subjects;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

/// <summary>A host refuses to start with a key that is not one, or with an address the mails could not use.</summary>
internal sealed class IdentityOptionsValidator : IValidateOptions<IdentityOptions>
{
    private const int KeyBytes = 32;

    public ValidateOptionsResult Validate(string? name, IdentityOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        List<string> failures = [];
        if (!IsKey(options.CodeKey))
            failures.Add($"{IdentityOptions.Section}:{nameof(options.CodeKey)} must be {KeyBytes} bytes in Base64.");

        if (!IsAddress(options.Console))
        {
            failures.Add(
                $"{IdentityOptions.Section}:{nameof(options.Console)} must be a whole HTTPS address ending in a slash; HTTP is only for localhost."
            );
        }

        if (Email.Create(options.Support).IsFailure)
            failures.Add($"{IdentityOptions.Section}:{nameof(options.Support)} must be an e-mail address.");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsKey(string key)
    {
        Span<byte> bytes = stackalloc byte[KeyBytes];
        return Convert.TryFromBase64String(key, bytes, out var written) && written == KeyBytes;
    }

    private static bool IsAddress(Uri? address) =>
        address is { IsAbsoluteUri: true, Query: "", Fragment: "" }
        && address.AbsolutePath[^1] == '/'
        && (IsOf(address, Uri.UriSchemeHttps) || (IsOf(address, Uri.UriSchemeHttp) && address.IsLoopback));

    private static bool IsOf(Uri address, string scheme) =>
        string.Equals(address.Scheme, scheme, StringComparison.Ordinal);
}
