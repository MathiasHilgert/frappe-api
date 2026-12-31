using System.Diagnostics.CodeAnalysis;
using Frappe.Audit.Application.Entries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Inspections.InspectPlatformTrail;

[SuppressMessage(
    "Frappe",
    "FRAPPE1020:A delicate read says what it showed",
    Justification = "A list shows many things and is about none of them."
)]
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
