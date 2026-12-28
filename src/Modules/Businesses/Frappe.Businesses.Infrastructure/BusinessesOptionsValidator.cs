using Microsoft.Extensions.Options;

namespace Frappe.Businesses.Infrastructure;

/// <summary>A host refuses to start with a key that is not one.</summary>
internal sealed class BusinessesOptionsValidator : IValidateOptions<BusinessesOptions>
{
    private const int KeyBytes = 32;

    public ValidateOptionsResult Validate(string? name, BusinessesOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        Span<byte> key = stackalloc byte[KeyBytes];
        if (Convert.TryFromBase64String(options.InvitationKey, key, out var written) && written == KeyBytes)
            return ValidateOptionsResult.Success;

        return ValidateOptionsResult.Fail(
            $"{BusinessesOptions.Section}:{nameof(options.InvitationKey)} must be {KeyBytes} bytes in Base64."
        );
    }
}
