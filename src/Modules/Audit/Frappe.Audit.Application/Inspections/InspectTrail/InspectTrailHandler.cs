using Frappe.Audit.Application.Entries;
using Frappe.Audit.Application.Ports;
using Frappe.Audit.Domain.Inspections;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Inspections.InspectTrail;

internal sealed class InspectTrailHandler(
    IAuditorLog log,
    IInspectionRepository inspections,
    ICurrentPrincipal principal,
    TimeProvider time
) : ICommandHandler<InspectTrail, Result<CursorPage<AuditLogEntry>>>
{
    public async ValueTask<Result<CursorPage<AuditLogEntry>>> Handle(
        InspectTrail command,
        CancellationToken cancellationToken
    )
    {
        // With none it would show what is of nobody, and tell no one.
        if (principal.TenantId is not { } tenant)
            return InspectionErrors.NoTenant;

        var entries = await log.ListAsync(
            tenant,
            TrailFilter.Of(command.Search, command.Kind, command.Result),
            command.Search.After?.Value,
            command.Search.Size.Value,
            cancellationToken
        );
        if (entries is null)
            return EntryErrors.NotFound(command.Search.After!.Value);

        inspections.Add(Inspection.Record(entries.Items.Count, time.GetUtcNow()));
        return entries;
    }
}
