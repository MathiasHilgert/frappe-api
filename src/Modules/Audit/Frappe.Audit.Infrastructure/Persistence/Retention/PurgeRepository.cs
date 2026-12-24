using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Retention;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Audit.Infrastructure.Persistence.Retention;

internal sealed class PurgeRepository(AuditDbContext context) : IPurgeRepository
{
    public async Task<IReadOnlyList<Purge>> ListOpenAsync(CancellationToken cancellationToken) =>
        await context
            .Purges.Where(purge => purge.PurgedAt == null)
            .OrderBy(purge => purge.PlannedAt)
            .ToListAsync(cancellationToken);

    public void Add(Purge purge) => context.Purges.Add(purge);
}
