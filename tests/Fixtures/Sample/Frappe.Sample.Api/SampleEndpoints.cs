using Frappe.Sample.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Sample.Api;

/// <summary>The sample module's routes (S2).</summary>
public static class SampleEndpoints
{
    /// <summary>Maps the sample module's routes on <paramref name="routes"/>.</summary>
    public static IEndpointRouteBuilder MapSample(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapGet("/sample", () => TypedResults.Ok(new SampleGreeting("Hello from the sample module."))).AllowAnonymous();
        return routes;
    }
}
