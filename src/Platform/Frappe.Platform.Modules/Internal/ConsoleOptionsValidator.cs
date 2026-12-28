using Microsoft.Extensions.Options;

namespace Frappe.Platform.Modules.Internal;

/// <summary>A host refuses to start with an address the mails could not use.</summary>
internal sealed class ConsoleOptionsValidator : IValidateOptions<ConsoleOptions>
{
    public ValidateOptionsResult Validate(string? name, ConsoleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (IsAddress(options.Address))
            return ValidateOptionsResult.Success;

        return ValidateOptionsResult.Fail(
            $"{ConsoleOptions.Section}:{nameof(options.Address)} must be a whole HTTPS address ending in a slash; HTTP is only for localhost."
        );
    }

    private static bool IsAddress(Uri? address) =>
        address is { IsAbsoluteUri: true, UserInfo: "", Query: "", Fragment: "" }
        && address.AbsolutePath[^1] == '/'
        && (IsOf(address, Uri.UriSchemeHttps) || (IsOf(address, Uri.UriSchemeHttp) && address.IsLoopback));

    private static bool IsOf(Uri address, string scheme) =>
        string.Equals(address.Scheme, scheme, StringComparison.Ordinal);
}
