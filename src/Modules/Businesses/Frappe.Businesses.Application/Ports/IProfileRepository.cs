using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.Application.Ports;

internal interface IProfileRepository
{
    void Add(Profile profile);

    /// <summary>
    /// Reads it and holds its row until the work ends. The answers of every language arrive while somebody edits, so whoever
    /// comes second waits, and finds what the first one left.
    /// </summary>
    Task<Profile?> HoldAsync(BusinessId id, CancellationToken cancellationToken);

    /// <summary>Writes the card again, if what it repeats of the profile changed.</summary>
    void KeepCard(Profile profile);

    /// <summary>Keeps the logo that the mails of the business carry, in place of the one there was; none to have no logo.</summary>
    Task KeepMailLogoAsync(BusinessId id, byte[]? png, CancellationToken cancellationToken);
}
