using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A global endpoint whose route starts with a value, so nothing names its resource.</summary>
internal sealed class UnnamedGlobalEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/{code}",
            async Task<Results<Ok<string>, Frappe.Platform.Http.ValidationProblem, ProblemHttpResult>> (
                IQueryHandler<ReadEverything, Result<string>> handler,
                CancellationToken cancellationToken
            ) => (await handler.Handle(new ReadEverything(), cancellationToken)).ToOk()
        );
}
