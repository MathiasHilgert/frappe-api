using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>It asks for a key that its handler never reads, so two clicks would do the work twice.</summary>
internal sealed class ForgottenKeyEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/forgotten-key",
                async Task<Results<Ok<string>, Frappe.Platform.Http.ValidationProblem, ProblemHttpResult>> (
                    IQueryHandler<ReadOwn, Result<string>> handler,
                    CancellationToken cancellationToken
                ) => (await handler.Handle(new ReadOwn(), cancellationToken)).ToOk()
            )
            .RequireIdempotency()
            .WorksInFoundTenant(
                (TimeProvider time, TenantClue _, CancellationToken _) =>
                    ValueTask.FromResult(Result.Of(Guid.CreateVersion7(time.GetUtcNow())))
            );
}
