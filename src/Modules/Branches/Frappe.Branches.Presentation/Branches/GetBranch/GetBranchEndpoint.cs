using Frappe.Branches.Application.Branches.GetBranch;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Branches.Application.Branches.GetBranch.GetBranch;

namespace Frappe.Branches.Presentation.Branches.GetBranch;

internal sealed class GetBranchEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/branches/{branchId}",
            async Task<Results<Ok<BranchResponse>, ValidationProblem, ProblemHttpResult>> (
                BranchId branchId,
                HttpResponse response,
                ICurrentLocale current,
                IQueryHandler<Query, Result<BranchResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Query(branchId), cancellationToken);
                if (result.IsSuccess)
                    response.Headers.ContentLanguage = current.Reader.Value;

                return result.ToOk();
            }
        );
}
