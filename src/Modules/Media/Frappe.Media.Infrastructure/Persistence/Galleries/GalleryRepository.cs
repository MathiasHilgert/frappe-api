using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Galleries;
using Frappe.Platform.Application.Abstractions.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Media.Infrastructure.Persistence.Galleries;

internal sealed class GalleryRepository(MediaDbContext context, ICurrentPrincipal principal, TimeProvider time)
    : IGalleryRepository
{
    // Two may look for the first time at once: both write it, one waits for the other, and each reads it when its turn comes.
    public async Task<Gallery> HoldAsync(CancellationToken cancellationToken)
    {
        var tenant = principal.TenantId!.Value.Value;
        var now = time.GetUtcNow();
#pragma warning disable RS0030 // It is not audited: it follows the business, and that is audited there.
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO media.galleries
                (id, tenant_id, is_closed, closed_revision, is_suspended, suspended_revision, rounds,
                 version, created_at, created_by, modified_at, modified_by)
            VALUES ({tenant}, {tenant}, false, 0, false, 0, 0, 1, {now}, 'system', {now}, 'system')
            ON CONFLICT (id) DO NOTHING
            """,
            cancellationToken
        );
#pragma warning restore RS0030
        return await context
            .Galleries.FromSql($"SELECT * FROM media.galleries WHERE id = {tenant} FOR UPDATE")
            .SingleAsync(cancellationToken);
    }

    // One that nobody made yet is open, and nothing was heard of it.
    public Task<GalleryState> LookAsync(CancellationToken cancellationToken)
    {
        GalleryId own = new(principal.TenantId!.Value.Value);
        return context
            .Galleries.Where(gallery => gallery.Id == own)
            .Select(gallery => new GalleryState(
                gallery.IsClosed,
                gallery.ClosedRevision,
                gallery.IsSuspended,
                gallery.SuspendedRevision,
                gallery.Rounds
            ))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
