using Frappe.Audit.Application.Entries;
using Frappe.Audit.Domain.Entries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Audit.Application.Entries.GetAuditEntry.GetAuditEntry;

namespace Frappe.Audit.Presentation.Entries.GetAuditEntry;

internal sealed class GetAuditEntryEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/audit-entries/{entryId}",
            async Task<Results<Ok<AuditEntryResponse>, ValidationProblem, ProblemHttpResult>> (
                EntryId entryId,
                IQueryHandler<Query, Result<AuditEntryResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Query(entryId), cancellationToken);
                return result.ToOk();
            }
        );
}
