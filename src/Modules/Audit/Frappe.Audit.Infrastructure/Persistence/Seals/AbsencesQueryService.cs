using Frappe.Audit.Application.Ports;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Audit.Infrastructure.Persistence.Seals;

internal sealed class AbsencesQueryService(AuditDbContext context, IAuditSeals seals) : IAbsencesQueryService
{
    public async Task<AuditAbsences> ReadAsync(CancellationToken cancellationToken)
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
                Until = erasure.ErasedAt ?? erasure.StartedAt,
            })
            .ToListAsync(cancellationToken);
        return new()
        {
            Erased = erasures
                .Select(erasure =>
                    (
                        erasure.Id,
                        erasure.Signature,
                        erasure.Until,
                        Actor: new ActorReference(erasure.ActorKind.Value, erasure.ActorKey.Value)
                    )
                )
                // The application may write one down. Only whoever holds the key of the seals can sign it.
                .Where(erasure =>
                    seals.IsErasureSigned(erasure.Id.Value, erasure.Actor, erasure.Until, erasure.Signature)
                )
                .GroupBy(erasure => erasure.Actor)
                .ToDictionary(one => one.Key, one => one.Max(erasure => erasure.Until)),
        };
    }
}
