using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.PasswordResets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.PasswordResets;

internal sealed class PasswordResetRepository(IdentityDbContext context) : IPasswordResetRepository
{
    public Task<PasswordReset?> GetAsync(PasswordResetId id, CancellationToken cancellationToken) =>
        context.PasswordResets.FirstOrDefaultAsync(reset => reset.Id == id, cancellationToken);

    public void Add(PasswordReset reset) => context.PasswordResets.Add(reset);
}
