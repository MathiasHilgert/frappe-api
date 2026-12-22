using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

internal interface IPasswordResetRepository
{
    Task<PasswordReset?> GetAsync(PasswordResetId id, CancellationToken cancellationToken);

    /// <summary>
    /// The reset, held until the unit of work ends: whoever else gives a code of it, or asks for another, waits for
    /// their turn.
    /// </summary>
    Task<PasswordReset?> GetHeldAsync(PasswordResetId id, CancellationToken cancellationToken);

    /// <summary>No reset of the address counts any more, but one.</summary>
    Task CloseOthersAsync(Email address, PasswordResetId used, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(PasswordReset reset);
}
