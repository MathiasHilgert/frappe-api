using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A global endpoint that lets whoever has no session into a tenant.</summary>
internal sealed class FoundForAnyoneEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/found-for-anyone",
                async Task<Results<Ok<string>, Frappe.Platform.Http.ValidationProblem, ProblemHttpResult>> (
                    IQueryHandler<ReadEverything, Result<string>> handler,
                    CancellationToken cancellationToken
                ) => (await handler.Handle(new ReadEverything(), cancellationToken)).ToOk()
            )
            .WorksInFoundTenant(
                (TimeProvider time, TenantClue _, CancellationToken _) =>
                    ValueTask.FromResult(Result.Of(Guid.CreateVersion7(time.GetUtcNow())))
            );
}
