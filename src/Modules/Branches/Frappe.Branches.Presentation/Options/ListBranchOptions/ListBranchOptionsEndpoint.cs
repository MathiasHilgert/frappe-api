using Frappe.Branches.Application.Options.ListBranchOptions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Branches.Application.Options.ListBranchOptions.ListBranchOptions;

namespace Frappe.Branches.Presentation.Options.ListBranchOptions;

internal sealed class ListBranchOptionsEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/branch-options",
            async Task<Results<Ok<BranchOptionsResponse>, ValidationProblem, ProblemHttpResult>> (
                HttpResponse response,
                ICurrentLocale current,
                IQueryHandler<Query, Result<BranchOptionsResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Query(), cancellationToken);
                if (result.IsSuccess)
                    response.Headers.ContentLanguage = current.Reader.Value;

                return result.ToOk();
            }
        );
}
