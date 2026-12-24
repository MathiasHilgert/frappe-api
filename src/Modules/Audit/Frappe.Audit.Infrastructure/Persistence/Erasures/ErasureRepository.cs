using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Erasures;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Audit.Infrastructure.Persistence.Erasures;

internal sealed class ErasureRepository(AuditDbContext context) : IErasureRepository
{
    public Task<Erasure?> GetAsync(ErasureId id, CancellationToken cancellationToken) =>
        context.Erasures.FirstOrDefaultAsync(erasure => erasure.Id == id, cancellationToken);

    public void Add(Erasure erasure) => context.Erasures.Add(erasure);
}
