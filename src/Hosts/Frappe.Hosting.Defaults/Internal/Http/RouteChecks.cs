using System.Reflection;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Http;
using Frappe.Platform.Modules;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>What the route of every endpoint of a module has to keep. One that does not fails the start.</summary>
internal sealed class RouteChecks(IServiceProvider services)
{
    /// <summary>The module of what each address starts with. Routing ignores case, so two that differ only by it are one.</summary>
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

        CheckOwner(route, type, isGlobal);
    }

    /// <summary>A global route names no tenant, and its keys have no tenant to live in until one is found.</summary>
    private static void CheckGlobal(RouteEndpoint route, Type type)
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
    }

    /// <summary>What a segment is called; <see langword="null"/> when each request says it.</summary>
    private static string? NameOf(RoutePatternPathSegment segment) =>
        segment.Parts is [RoutePatternLiteralPart name] ? name.Content : null;

    private static bool Reads<TPort>(Type handler) =>
        handler
            .GetConstructors()
            .SelectMany(constructor => constructor.GetParameters())
            .Any(parameter => parameter.ParameterType == typeof(TPort));

    /// <summary>
    /// Only whoever is signed in enters a tenant the server finds, and a route that names its tenant has nothing to find.
    /// </summary>
    private void CheckFoundTenant(RouteEndpoint route, MethodInfo method, Type type, bool isGlobal)
    {
        if (route.Metadata.GetMetadata<FoundTenantMetadata>() is not { } finder)
            return;

        if (!isGlobal)
        {
            throw new InvalidOperationException(
                $"{type.Name} is below a business, which its route already names: only a global endpoint works in a tenant that is found."
            );
        }

        var plan = EndpointPlan.For(method, services);
        if (plan.Descriptor.Policy is not SelfAttribute)
        {
            throw new InvalidOperationException(
                $"{type.Name} works in a tenant that is found, so {plan.Descriptor.Message.Name} must be [Self]: nobody enters one without a session."
            );
        }

        if (!services.GetRequiredService<IServiceProviderIsService>().IsService(finder.Port))
        {
            throw new InvalidOperationException(
                $"{type.Name} works in a tenant that {finder.Port.Name} finds, and nobody registered it."
            );
        }

        // The platform keeps no key here, and a caller who sends one is told that a repeated request has one effect.
        if (route.Metadata.GetMetadata<IdempotencyMetadata>() is not null && !Reads<ICurrentRequestKey>(plan.Handler))
        {
            throw new InvalidOperationException(
                $"{type.Name} requires an {IdempotencyMetadata.Header} and works in a tenant that is found, so its module keeps the key: {plan.Handler.Name} must take {nameof(ICurrentRequestKey)}."
            );
        }
    }

    /// <summary>
    /// A route carries no module in its path, so what its address starts with belongs to one: nobody has to know our
    /// folders to tell two things apart.
    /// </summary>
    private void CheckOwner(RouteEndpoint route, Type type, bool isGlobal)
    {
        var module = route.Metadata.OfType<ModuleRoutes>().First().Module;
        var resource = isGlobal ? GlobalResourceOf(route, type, module) : ResourceBelowATenant(route, type, module);
        if (_owners.TryAdd(resource, module) || string.Equals(_owners[resource], module, StringComparison.Ordinal))
            return;

        throw new InvalidOperationException(
            $"{type.Name} maps '{resource}', which the module '{_owners[resource]}' already owns: routes carry no module in their path, so give what is yours a name of its own."
        );
    }

    private string GlobalResourceOf(RouteEndpoint route, Type type, string module)
    {
        // The first segment is the version.
        var names = route.RoutePattern.PathSegments.Skip(1).Select(NameOf).ToList();
        if (names is not [{ } resource, ..])
        {
            throw new InvalidOperationException(
                $"{type.Name} is global, so its route must start with the name of its resource: '/countries'."
            );
        }

        if (string.Equals(resource, TenantRoutes.Segment, StringComparison.OrdinalIgnoreCase))
        {
            if (names.Count == 1 && IsTenantOwner(module))
                return resource;

            throw new InvalidOperationException(
                $"{type.Name} is global and maps '/{resource}', where the routes of a tenant live: it would answer for a tenant nobody checked. Only the module that owns the tenants maps the collection, and nothing below it."
            );
        }

        if (!string.Equals(resource, GlobalRoutes.Own, StringComparison.OrdinalIgnoreCase) || names.Count == 1)
            return resource;

        if (names[1] is { } mine)
            return $"{resource}/{mine}";

        throw new InvalidOperationException(
            $"{type.Name} maps '/{resource}', where what comes next says whose it is: it must be the name of its resource, as in '/{resource}/sessions'."
        );
    }

    private string ResourceBelowATenant(RouteEndpoint route, Type type, string module)
    {
        // The version, the collection and the tenant come first.
        var names = route.RoutePattern.PathSegments.Skip(3).Select(NameOf).ToList();
        if (names is [{ } resource, ..])
            return $"{TenantRoutes.Segment}/{{{TenantRoutes.Parameter}}}/{resource}";

        if (names.Count == 0 && IsTenantOwner(module))
            return $"{TenantRoutes.Segment}/{{{TenantRoutes.Parameter}}}";

        throw new InvalidOperationException(
            $"{type.Name} is below a business, so its route must start with the name of its resource: '/orders'. Only the module that owns the tenants answers for the business itself."
        );
    }

    private bool IsTenantOwner(string module) =>
        string.Equals(services.GetService<TenantOwner>()?.Module, module, StringComparison.Ordinal);
}
