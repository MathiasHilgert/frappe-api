using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>Its port was never registered, which nobody would know until the first request.</summary>
internal sealed class FoundByNobodyEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/found-by-nobody",
                async Task<Results<Ok<string>, Frappe.Platform.Http.ValidationProblem, ProblemHttpResult>> (
                    IQueryHandler<ReadOwn, Result<string>> handler,
                    CancellationToken cancellationToken
                ) => (await handler.Handle(new ReadOwn(), cancellationToken)).ToOk()
            )
            .WorksInFoundTenant(
                (OnlyTheseTypes _, TenantClue _, CancellationToken _) =>
                    ValueTask.FromResult(Result.Of(Guid.CreateVersion7()))
            );
}
