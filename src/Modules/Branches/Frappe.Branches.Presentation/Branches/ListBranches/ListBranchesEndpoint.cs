using Frappe.Branches.Application.Branches.ListBranches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Branches.Application.Branches.ListBranches.ListBranches;

namespace Frappe.Branches.Presentation.Branches.ListBranches;

internal sealed class ListBranchesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/branches",
            async Task<Results<Ok<CursorPage<BranchSummary>>, ValidationProblem, ProblemHttpResult>> (
                bool? closed,
                int? limit,
                string? cursor,
                IQueryHandler<Query, Result<CursorPage<BranchSummary>>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var v = new RequestValidator();
                var page = v.Query(PageRequest.Create(limit, cursor));
                var query = v.Build(() => new Query(page, closed ?? false));
                if (query.IsFailure)
                    return query.ToValidationProblem();

                var result = await handler.Handle(query.Value, cancellationToken);
                return result.ToOk();
            }
        );
}
