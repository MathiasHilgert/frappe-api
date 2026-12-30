using System.Reflection;
using Frappe.Platform.Http;
using Frappe.Platform.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>Maps the endpoints of every module under its route group: one per API version, below the tenant unless the endpoint is global.</summary>
internal static class ModuleEndpoints
{
    /// <summary>What the platform itself may answer on any tenant route, whatever the endpoint declares.</summary>
    private static readonly int[] PlatformStatuses =
    [
        StatusCodes.Status401Unauthorized,
        StatusCodes.Status403Forbidden,
        StatusCodes.Status404NotFound,
        StatusCodes.Status409Conflict,
        StatusCodes.Status429TooManyRequests,
        StatusCodes.Status503ServiceUnavailable,
    ];

    /// <summary>
    /// A global route names no tenant: the platform refuses a credential nobody accepts, and no credential at all when
    /// the route is of the caller's own; it limits it, and says when something it needs is out of reach. The 403 of a
    /// delicate change is declared by its endpoint.
    /// </summary>
    private static readonly int[] GlobalStatuses =
    [
        StatusCodes.Status401Unauthorized,
        StatusCodes.Status429TooManyRequests,
        StatusCodes.Status503ServiceUnavailable,
    ];

    public static void MapModuleEndpoints(this WebApplication app)
    {
        foreach (var module in app.Services.GetServices<ModuleDescriptor>())
        {
            var endpoints = module
                .Assemblies.SelectMany(assembly => assembly.GetTypes())
                .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IEndpoint).IsAssignableFrom(type))
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .Select(type => (IEndpoint)Activator.CreateInstance(type, nonPublic: true)!);

            var groups = endpoints
                .GroupBy(endpoint => (endpoint.Version, IsGlobal: endpoint is IGlobalEndpoint))
                .OrderBy(group => group.Key);
            foreach (var routes in groups)
            {
                var (version, isGlobal) = routes.Key;

                // The prefix, the tenant and the unit of work are applied here, once, never per endpoint.
                var group = app.MapGroup(isGlobal ? GlobalRoutes.Prefix(version) : TenantRoutes.Prefix(version))
                    .AddEndpointFilterFactory(EndpointTrigger.Create)
                    .WithTags(module.Name)
                    .WithMetadata(new ModuleRoutes(module.Name))
                    .WithMetadata([.. (isGlobal ? GlobalStatuses : PlatformStatuses).Select(ProblemBody.Response)]);
                ((IEndpointConventionBuilder)group).Finally(SayWhoMayCall);
                foreach (var endpoint in routes)
                    endpoint.Map(group);
            }
        }

        // Building the routes now reads every endpoint: one that injects no handler fails the start, not the
        // first request.
        var checks = new RouteChecks(app.Services);
        foreach (var source in ((IEndpointRouteBuilder)app).DataSources)
        {
            foreach (var endpoint in source.Endpoints.OfType<RouteEndpoint>())
                checks.Check(endpoint);
        }
    }

    /// <summary>
    /// Leaves on the route what has to be known before its request is read. Routing would refuse a media type first, and in
    /// place of the route: that is left to whoever reads the body, who answers the same.
    /// </summary>
    private static void SayWhoMayCall(EndpointBuilder route)
    {
        if (route.Metadata.OfType<MethodInfo>().FirstOrDefault() is not { } method)
            return;

        route.Metadata.Add(EndpointPlan.For(method, route.ApplicationServices));
        foreach (var accepted in route.Metadata.OfType<IAcceptsMetadata>().ToArray())
            route.Metadata.Remove(accepted);
    }
}
