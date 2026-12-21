using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A route of a business that asks for no permission, only for a session: every member would reach it.</summary>
internal sealed class OwnInABusinessEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/own",
            async Task<Results<Ok<string>, Frappe.Platform.Http.ValidationProblem, ProblemHttpResult>> (
                IQueryHandler<ReadOwn, Result<string>> handler,
                CancellationToken cancellationToken
            ) => (await handler.Handle(new ReadOwn(), cancellationToken)).ToOk()
        );
}
