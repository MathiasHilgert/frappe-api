using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

/// <summary>A host refuses to start with a key that is not one.</summary>
internal sealed class IdentityOptionsValidator : IValidateOptions<IdentityOptions>
{
    private const int KeyBytes = 32;

    public ValidateOptionsResult Validate(string? name, IdentityOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (IsKey(options.CodeKey))
            return ValidateOptionsResult.Success;

        return ValidateOptionsResult.Fail(
            $"{IdentityOptions.Section}:{nameof(options.CodeKey)} must be {KeyBytes} bytes in Base64."
        );
    }

    private static bool IsKey(string key)
    {
        Span<byte> bytes = stackalloc byte[KeyBytes];
        return Convert.TryFromBase64String(key, bytes, out var written) && written == KeyBytes;
    }
}
