using System.Reflection;
using Frappe.Platform.Http;
using Frappe.Platform.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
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
                foreach (var endpoint in routes)
                    endpoint.Map(group);
            }
        }

        // Building the routes now reads every endpoint: one that injects no handler fails the start, not the
        // first request.
        // Routing ignores case, so two resources that differ only by it are one.
        Dictionary<string, string> owners = new(StringComparer.OrdinalIgnoreCase);
        foreach (var source in ((IEndpointRouteBuilder)app).DataSources)
        {
            foreach (var endpoint in source.Endpoints.OfType<RouteEndpoint>())
                CheckGlobal(endpoint, owners);
        }
    }

    /// <summary>A global route names no tenant, and its keys would have no tenant to live in.</summary>
    private static void CheckGlobal(RouteEndpoint route, Dictionary<string, string> owners)
    {
        if (
            // The first of each is what the platform set: an endpoint can add metadata after it, never before.
            route.Metadata.OfType<MethodInfo>().FirstOrDefault()
                is not { } method
            || EndpointPlan.FindEndpoint(method) is not { } type
            || !typeof(IGlobalEndpoint).IsAssignableFrom(type)
        )
            return;

        if (route.RoutePattern.GetParameter(TenantRoutes.Parameter) is not null)
        {
            throw new InvalidOperationException(
                $"{type.Name} is global, so its route cannot carry '{TenantRoutes.Parameter}': nothing would check who may know that tenant."
            );
        }

        if (route.Metadata.GetMetadata<IdempotencyMetadata>() is not null)
        {
            throw new InvalidOperationException(
                $"{type.Name} is global and requires an {IdempotencyMetadata.Header}, which is stored inside a tenant."
            );
        }

        // Global routes carry no module in their path, so the first segment after the version is the whole name.
        if (route.RoutePattern.PathSegments.Skip(1).FirstOrDefault()?.Parts is not [RoutePatternLiteralPart name])
        {
            throw new InvalidOperationException(
                $"{type.Name} is global, so its route must start with the name of its resource: '/countries'."
            );
        }

        var resource = name.Content;
        if (string.Equals(resource, TenantRoutes.Segment, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"{type.Name} is global and maps '/{resource}', where the routes of a tenant live: it would answer for a tenant nobody checked."
            );
        }

        var module = route.Metadata.OfType<ITagsMetadata>().FirstOrDefault() is { Tags: [var tag, ..] }
            ? tag
            : string.Empty;
        if (owners.TryAdd(resource, module) || string.Equals(owners[resource], module, StringComparison.Ordinal))
            return;

        throw new InvalidOperationException(
            $"{type.Name} maps the global resource '{resource}', which the module '{owners[resource]}' already owns: global routes carry no module in their path."
        );
    }
}
