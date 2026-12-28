using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A route that names its business and says that somebody else finds it.</summary>
internal sealed class FoundInABusinessEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/found",
                async Task<Results<Ok<string>, Frappe.Platform.Http.ValidationProblem, ProblemHttpResult>> (
                    IQueryHandler<ReadGuarded, Result<string>> handler,
                    CancellationToken cancellationToken
                ) => (await handler.Handle(new ReadGuarded(), cancellationToken)).ToOk()
            )
            .WorksInFoundTenant(
                (TimeProvider time, TenantClue _, CancellationToken _) =>
                    ValueTask.FromResult(Result.Of(Guid.CreateVersion7(time.GetUtcNow())))
            );
}
