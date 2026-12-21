using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Recoveries;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Recoveries;

internal sealed class AccountRecoveryRepository(IdentityDbContext context) : IAccountRecoveryRepository
{
    public Task<bool> HasAsync(AccountRecoveryId id, CancellationToken cancellationToken) =>
        context.AccountRecoveries.AsNoTracking().AnyAsync(recovery => recovery.Id == id, cancellationToken);

    public void Add(AccountRecovery recovery) => context.AccountRecoveries.Add(recovery);
}
