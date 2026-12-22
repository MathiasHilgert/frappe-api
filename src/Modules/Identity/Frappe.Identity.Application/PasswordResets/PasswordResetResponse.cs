using Frappe.Identity.Domain.PasswordResets;

namespace Frappe.Identity.Application.PasswordResets;

/// <summary>A code is on its way, if the address has an account. The answer is the same when it has none.</summary>
/// <param name="PasswordResetId">What the code is given with.</param>
/// <param name="CodeExpiresAt">Until when the code is good.</param>
/// <param name="NextCodeAt">
/// From when another mail may be asked for. An address that used up the ones of its hour waits longer: the 429 says how
/// long.
/// </param>
internal sealed record PasswordResetResponse(
    Guid PasswordResetId,
    DateTimeOffset CodeExpiresAt,
    DateTimeOffset NextCodeAt
)
{
    public static PasswordResetResponse Of(PasswordReset reset)
    {
        ArgumentNullException.ThrowIfNull(reset);
        return new(reset.Id.Value, reset.Code.ExpiresAt, reset.Code.NextAt);
    }
}
