using System.Reflection;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>What the route of every endpoint of a module has to keep. One that does not fails the start.</summary>
internal sealed class RouteChecks(IServiceProvider services)
{
    /// <summary>The module of each resource. Routing ignores case, so two that differ only by it are one.</summary>
    private readonly Dictionary<string, string> _owners = new(StringComparer.OrdinalIgnoreCase);

    public void Check(RouteEndpoint route)
    {
        // The first of each is what the platform set: an endpoint can add metadata after it, never before.
        if (
            route.Metadata.OfType<MethodInfo>().FirstOrDefault() is not { } method
            || EndpointPlan.FindEndpoint(method) is not { } type
        )
        {
            return;
        }

        var isGlobal = typeof(IGlobalEndpoint).IsAssignableFrom(type);
        CheckFoundTenant(route, method, type, isGlobal);
        if (isGlobal)
            CheckGlobal(route, type);
    }

    /// <summary>
    /// Only whoever is signed in enters a tenant the server finds, and a route that names its tenant has nothing to find.
    /// </summary>
    private void CheckFoundTenant(RouteEndpoint route, MethodInfo method, Type type, bool isGlobal)
    {
        if (route.Metadata.GetMetadata<FoundTenantMetadata>() is null)
            return;

        if (!isGlobal)
        {
            throw new InvalidOperationException(
                $"{type.Name} is below a business, which its route already names: only a global endpoint works in a tenant that is found."
            );
        }

        var descriptor = EndpointPlan.For(method, services).Descriptor;
        if (descriptor.Policy is not SelfAttribute)
        {
            throw new InvalidOperationException(
                $"{type.Name} works in a tenant that is found, so {descriptor.Message.Name} must be [Self]: nobody enters one without a session."
            );
        }
    }

    /// <summary>A global route names no tenant, and its keys have no tenant to live in until one is found.</summary>
    private void CheckGlobal(RouteEndpoint route, Type type)
    {
        if (route.RoutePattern.GetParameter(TenantRoutes.Parameter) is not null)
        {
            throw new InvalidOperationException(
                $"{type.Name} is global, so its route cannot carry '{TenantRoutes.Parameter}': nothing would check who may know that tenant."
            );
        }

        if (
            route.Metadata.GetMetadata<IdempotencyMetadata>() is not null
            && route.Metadata.GetMetadata<FoundTenantMetadata>() is null
        )
        {
            throw new InvalidOperationException(
                $"{type.Name} is global and requires an {IdempotencyMetadata.Header}, which is stored inside a tenant: only one that works in a tenant that is found may keep it."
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
        if (_owners.TryAdd(resource, module) || string.Equals(_owners[resource], module, StringComparison.Ordinal))
            return;

        throw new InvalidOperationException(
            $"{type.Name} maps the global resource '{resource}', which the module '{_owners[resource]}' already owns: global routes carry no module in their path."
        );
    }
}
