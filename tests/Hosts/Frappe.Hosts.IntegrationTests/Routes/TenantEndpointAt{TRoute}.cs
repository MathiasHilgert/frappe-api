using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosts.IntegrationTests.Routes;

/// <summary>An endpoint below a business, wherever the test says.</summary>
/// <typeparam name="TRoute">Where it is.</typeparam>
internal sealed class TenantEndpointAt<TRoute> : IEndpoint
    where TRoute : IRoute
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            TRoute.Pattern,
            async Task<Results<Ok<string>, Frappe.Platform.Http.ValidationProblem, ProblemHttpResult>> (
                IQueryHandler<ReadGuarded, Result<string>> handler,
                CancellationToken cancellationToken
            ) => (await handler.Handle(new ReadGuarded(), cancellationToken)).ToOk()
        );
}
