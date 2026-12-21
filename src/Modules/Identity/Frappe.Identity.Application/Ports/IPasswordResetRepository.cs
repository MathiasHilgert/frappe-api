using Frappe.Identity.Domain.PasswordResets;

namespace Frappe.Identity.Application.Ports;

internal interface IPasswordResetRepository
{
    Task<PasswordReset?> GetAsync(PasswordResetId id, CancellationToken cancellationToken);

    void Add(PasswordReset reset);
}
