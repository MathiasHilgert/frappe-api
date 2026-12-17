using Frappe.Platform.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>An endpoint that calls no handler: there is nothing for the platform to run it as.</summary>
internal sealed class BrokenEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) => app.MapGet("/broken", () => "never served");
}
