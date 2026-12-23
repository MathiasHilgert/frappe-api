using Frappe.Audit.Application.Entries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Audit.Application.Entries.ListAuditEntries.ListAuditEntries;

namespace Frappe.Audit.Presentation.Entries.ListAuditEntries;

internal sealed class ListAuditEntriesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/audit-entries",
            async Task<Results<Ok<CursorPage<AuditEntryResponse>>, ValidationProblem, ProblemHttpResult>> (
                [AsParameters] ListAuditEntriesRequest request,
                IQueryHandler<Query, Result<CursorPage<AuditEntryResponse>>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var query = request.ToQuery();
                if (query.IsFailure)
                    return query.ToValidationProblem();

                var result = await handler.Handle(query.Value, cancellationToken);
                return result.ToOk();
            }
        );
}
