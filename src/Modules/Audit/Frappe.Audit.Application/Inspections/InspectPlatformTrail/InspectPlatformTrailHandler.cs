using Frappe.Audit.Application.Entries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Inspections.InspectPlatformTrail;

internal sealed class InspectPlatformTrailHandler(IAuditorLog log)
    : IQueryHandler<InspectPlatformTrail, Result<CursorPage<AuditLogEntry>>>
{
    public async ValueTask<Result<CursorPage<AuditLogEntry>>> Handle(
        InspectPlatformTrail query,
        CancellationToken cancellationToken
    )
    {
        var entries = await log.ListAsync(
            tenant: null,
            TrailFilter.Of(query.Search, query.Kind, query.Result),
            query.Search.After?.Value,
            query.Search.Size.Value,
            cancellationToken
        );
        return entries is null ? EntryErrors.NotFound(query.Search.After!.Value) : entries;
    }
}
