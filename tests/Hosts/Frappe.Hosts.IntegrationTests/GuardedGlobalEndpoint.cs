using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A global endpoint that asks for a permission, which nobody holds outside a tenant.</summary>
internal sealed class GuardedGlobalEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/guarded",
            async Task<Results<Ok<string>, Frappe.Platform.Http.ValidationProblem, ProblemHttpResult>> (
                IQueryHandler<ReadGuarded, Result<string>> handler,
                CancellationToken cancellationToken
            ) => (await handler.Handle(new ReadGuarded(), cancellationToken)).ToOk()
        );
}
