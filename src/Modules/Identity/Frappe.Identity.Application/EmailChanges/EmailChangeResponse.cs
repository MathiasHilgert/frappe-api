using Frappe.Identity.Domain.EmailChanges;

namespace Frappe.Identity.Application.EmailChanges;

/// <summary>A code is on its way to the new address.</summary>
/// <param name="EmailChangeId">What the code is given with.</param>
/// <param name="CodeExpiresAt">Until when the code is good.</param>
/// <param name="NextCodeAt">
/// From when another mail may be asked for. An address that used up the ones of its hour waits longer: the 429 says how
/// long.
/// </param>
internal sealed record EmailChangeResponse(Guid EmailChangeId, DateTimeOffset CodeExpiresAt, DateTimeOffset NextCodeAt)
{
    public static EmailChangeResponse Of(EmailChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return new(change.Id.Value, change.Code.ExpiresAt, change.Code.NextAt);
    }
}
