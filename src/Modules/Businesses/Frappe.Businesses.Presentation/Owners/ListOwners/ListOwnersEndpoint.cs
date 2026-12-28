using Frappe.Businesses.Application.Owners.ListOwners;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Businesses.Application.Owners.ListOwners.ListOwners;

namespace Frappe.Businesses.Presentation.Owners.ListOwners;

internal sealed class ListOwnersEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/owners",
            async Task<Results<Ok<BusinessOwners>, ValidationProblem, ProblemHttpResult>> (
                IQueryHandler<Query, Result<BusinessOwners>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new(), cancellationToken);
                return result.ToOk();
            }
        );
}
