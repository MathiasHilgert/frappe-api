using Frappe.Identity.Domain.Registrations;

namespace Frappe.Identity.Application.Registrations;

/// <summary>A code is on its way. The answer is the same whether the address has an account or not.</summary>
/// <param name="RegistrationId">What the code is given with.</param>
/// <param name="CodeExpiresAt">Until when the code is good.</param>
/// <param name="NextCodeAt">
/// From when another mail may be asked for. An address that used up the ones of its hour waits longer: the 429 says how
/// long.
/// </param>
internal sealed record RegistrationResponse(
    Guid RegistrationId,
    DateTimeOffset CodeExpiresAt,
    DateTimeOffset NextCodeAt
)
{
    public static RegistrationResponse Of(Registration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        return new(registration.Id.Value, registration.Code.ExpiresAt, registration.Code.NextAt);
    }
}
