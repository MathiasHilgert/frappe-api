using System.Reflection;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Http;
using Frappe.Platform.Modules;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>What the platform reads once from an endpoint, when the route is built.</summary>
/// <param name="Descriptor">The trigger: its message, its policy, its module.</param>
/// <param name="ServiceArguments">The arguments of the endpoint that come from dependency injection.</param>
/// <param name="IsGlobal">Whether its route names no tenant.</param>
/// <param name="Handler">The class that does the work.</param>
internal sealed record EndpointPlan(
    TriggerDescriptor Descriptor,
    IReadOnlyList<EndpointPlan.ServiceArgument> ServiceArguments,
    bool IsGlobal,
    Type Handler
)
{
    /// <summary>Whether the pipeline refuses whoever comes with no session.</summary>
    public bool NeedsSession => Descriptor.Policy is not { AdmitsAnyone: true };

    public static EndpointPlan For(MethodInfo method, IServiceProvider services)
    {
        var endpoint = EndpointOf(method);
        var parameters = method.GetParameters();
        var handlers = parameters.Where(parameter => IsHandler(parameter.ParameterType)).ToList();
        if (handlers.Count != 1)
        {
            throw new InvalidOperationException(
                $"{endpoint.Name} must inject exactly one command or query handler; it injects {handlers.Count}."
            );
        }

        var contract = handlers[0].ParameterType;
        var module = TriggerDescriptor.ModuleOf(endpoint.Assembly);
        var implementations = services
            .GetServices<ModuleDescriptor>()
            .Where(descriptor => string.Equals(descriptor.Name, module, StringComparison.Ordinal))
            .SelectMany(descriptor => descriptor.Assemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && contract.IsAssignableFrom(type))
            .ToList();
        if (implementations.Count != 1)
        {
            throw new InvalidOperationException(
                $"{endpoint.Name} dispatches {contract.GetGenericArguments()[0].Name}, which has {implementations.Count} handlers in the module '{module}'."
            );
        }

        var descriptor = TriggerDescriptor.For(
            TriggerKind.Endpoint,
            endpoint.Name,
            contract.GetGenericArguments()[0],
            implementations[0]
        );
        var isGlobal = typeof(IGlobalEndpoint).IsAssignableFrom(endpoint);
        if (isGlobal && descriptor.Policy is not (PublicAttribute or SelfAttribute))
        {
            throw new InvalidOperationException(
                $"{endpoint.Name} is global, so {descriptor.Message.Name} must be [Public] or [Self]: a permission is granted inside a tenant."
            );
        }

        if (!isGlobal && descriptor.Policy is SelfAttribute)
        {
            throw new InvalidOperationException(
                $"{endpoint.Name} is below a business, so {descriptor.Message.Name} cannot be [Self]: what is done in a business asks for a permission. What is the caller's own goes on a global endpoint."
            );
        }

        var isService = services.GetRequiredService<IServiceProviderIsService>();
        return new EndpointPlan(
            descriptor,
            [
                .. parameters
                    .Select((parameter, index) => new ServiceArgument(index, parameter.ParameterType))
                    .Where(argument => isService.IsService(argument.Type)),
            ],
            isGlobal,
            implementations[0]
        );
    }

    /// <summary>The <see cref="IEndpoint"/> class whose <c>Map</c> declared the route handler, if one did.</summary>
    public static Type? FindEndpoint(MethodInfo method)
    {
        var type = method.DeclaringType;
        while (type is { DeclaringType: { } outer })
            type = outer;

        return type is not null && typeof(IEndpoint).IsAssignableFrom(type) ? type : null;
    }

    private static Type EndpointOf(MethodInfo method)
    {
        var type = FindEndpoint(method);
        if (type is null)
        {
            throw new InvalidOperationException(
                $"The route handler {method.Name} is not declared in the Map method of an {nameof(IEndpoint)} class."
            );
        }

        return type;
    }

    private static bool IsHandler(Type type) =>
        type.IsGenericType
        && (
            type.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
            || type.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
        );

    /// <summary>One argument that is resolved again from the scope of every attempt.</summary>
    internal readonly record struct ServiceArgument(int Index, Type Type);
}
