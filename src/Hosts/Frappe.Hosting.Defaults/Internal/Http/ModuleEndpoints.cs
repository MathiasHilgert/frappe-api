using Frappe.Platform.Http;
using Frappe.Platform.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>Maps the endpoints of every module under its tenant route group, one group per API version.</summary>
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

            foreach (var version in endpoints.GroupBy(endpoint => endpoint.Version).OrderBy(group => group.Key))
            {
                // The prefix, the tenant and the unit of work are applied here, once, never per endpoint.
                var group = app.MapGroup(TenantRoutes.Prefix(version.Key))
                    .AddEndpointFilterFactory(EndpointTrigger.Create)
                    .WithTags(module.Name)
                    .WithMetadata([.. PlatformStatuses.Select(ProblemBody.Response)]);
                foreach (var endpoint in version)
                    endpoint.Map(group);
            }
        }

        // Building the routes now reads every endpoint: one that injects no handler fails the start, not the
        // first request.
        foreach (var source in ((IEndpointRouteBuilder)app).DataSources)
            _ = source.Endpoints.Count;
    }
}
