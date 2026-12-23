using Frappe.Audit.Application.Ports;
using Frappe.Audit.Application.Seals;
using Frappe.Audit.Domain.Retention;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Audit.Infrastructure.Persistence.Seals;

internal sealed class AbsencesQueryService(AuditDbContext context, RetentionPolicy policy, IAuditSeals seals)
    : IAbsencesQueryService
{
    public async Task<AuditAbsences> ReadAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        // One that did not finish may have emptied something already.
        var erasures = await context
            .Erasures.AsNoTracking()
            .Select(erasure => new
            {
                erasure.Id,
                erasure.ActorKind,
                erasure.ActorKey,
                erasure.Signature,
            })
            .ToListAsync(cancellationToken);
        return new()
        {
            KeptSince = policy.Since(now),
            Erased = erasures
                .Select(erasure =>
                    (
                        erasure.Id,
                        erasure.Signature,
                        Actor: new ActorReference(erasure.ActorKind.Value, erasure.ActorKey.Value)
                    )
                )
                // The application may write one down. Only whoever holds the key of the seals can sign it.
                .Where(erasure => seals.IsErasureSigned(erasure.Id.Value, erasure.Actor, erasure.Signature))
                .Select(erasure => erasure.Actor)
                .ToHashSet(),
        };
    }
}
