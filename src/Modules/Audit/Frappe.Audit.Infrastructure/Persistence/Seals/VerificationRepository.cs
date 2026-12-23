using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Seals;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Audit.Infrastructure.Persistence.Seals;

internal sealed class VerificationRepository(AuditDbContext context) : IVerificationRepository
{
    public async Task<IReadOnlyList<SealNumber>> LastBrokenAsync(CancellationToken cancellationToken) =>
        await context
            .Verifications.AsNoTracking()
            .OrderByDescending(verification => verification.VerifiedAt)
            .Select(verification => verification.StillBroken)
            .FirstOrDefaultAsync(cancellationToken)
        ?? [];

    public void Add(Verification verification) => context.Verifications.Add(verification);
}
