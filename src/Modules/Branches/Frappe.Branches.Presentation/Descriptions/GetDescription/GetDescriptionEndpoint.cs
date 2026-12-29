using Frappe.Branches.Application.Descriptions.GetDescription;
using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Branches.Application.Descriptions.GetDescription.GetDescription;

namespace Frappe.Branches.Presentation.Descriptions.GetDescription;

internal sealed class GetDescriptionEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/branches/{branchId}/description",
            async Task<Results<Ok<BranchDescriptionResponse>, ValidationProblem, ProblemHttpResult>> (
                BranchId branchId,
                HttpResponse response,
                IQueryHandler<Query, Result<BranchDescriptionResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Query(branchId), cancellationToken);
                if (result.IsSuccess)
                    response.Headers.ContentLanguage = result.Value.Language;

                return result.ToOk();
            }
        );
}
