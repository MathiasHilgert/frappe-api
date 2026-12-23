using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>A key that is no key is found when the host starts, and not an hour later.</summary>
internal sealed class AuditSealOptionsValidator : IValidateOptions<AuditSealOptions>
{
    public ValidateOptionsResult Validate(string? name, AuditSealOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return AuditSigner.IsKey(options.SigningKey)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail($"{AuditSealOptions.Section}:SigningKey must be a 256-bit key in base 64.");
    }
}
