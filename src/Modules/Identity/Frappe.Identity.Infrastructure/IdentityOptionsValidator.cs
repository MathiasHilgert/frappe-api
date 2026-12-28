using Frappe.Identity.Domain.Subjects;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

/// <summary>A host refuses to start with a key that is not one, or with a support nobody could write to.</summary>
internal sealed class IdentityOptionsValidator : IValidateOptions<IdentityOptions>
{
    private const int KeyBytes = 32;

    public ValidateOptionsResult Validate(string? name, IdentityOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        List<string> failures = [];
        if (!IsKey(options.CodeKey))
            failures.Add($"{IdentityOptions.Section}:{nameof(options.CodeKey)} must be {KeyBytes} bytes in Base64.");

        if (Email.Create(options.Support).IsFailure)
            failures.Add($"{IdentityOptions.Section}:{nameof(options.Support)} must be an e-mail address.");

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsKey(string key)
    {
        Span<byte> bytes = stackalloc byte[KeyBytes];
        return Convert.TryFromBase64String(key, bytes, out var written) && written == KeyBytes;
    }
}
