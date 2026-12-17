using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Application.Abstractions.Webhooks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Platform.Modules.Internal;

/// <summary>Registers what a module holds by convention: its handlers, its facade and the adapters of its ports.</summary>
internal static class ModuleScanner
{
    /// <summary>Where a module declares what it implements itself: its ports, and the facade other modules read.</summary>
    private static readonly string[] PortSuffixes = [".Application", ".Contracts"];

    private static readonly Type[] WebhookPorts = [typeof(IWebhookVerifier), typeof(IWebhookTranslator)];

    public static void Register(IModuleBuilder module)
    {
        var ports = module
            .Assemblies.Where(assembly =>
                PortSuffixes.Any(suffix => assembly.GetName().Name!.EndsWith(suffix, StringComparison.Ordinal))
            )
            .ToHashSet();

        foreach (var type in module.Assemblies.SelectMany(assembly => assembly.GetTypes()).Where(IsConcreteClass))
        {
            // A module holds one verifier and one translator per provider, so they are registered as lists.
            foreach (var port in WebhookPorts.Where(port => port.IsAssignableFrom(type)))
                module.Services.TryAddEnumerable(ServiceDescriptor.Scoped(port, type));

            foreach (var contract in type.GetInterfaces())
            {
                if (IsHandler(contract) || (ports.Contains(contract.Assembly) && !contract.IsGenericType))
                    module.Services.TryAddScoped(contract, type);
            }
        }
    }

    private static bool IsConcreteClass(Type type) =>
        type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false };

    private static bool IsHandler(Type contract) =>
        contract.IsGenericType
        && (
            contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
            || contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
            || contract.GetGenericTypeDefinition() == typeof(INotificationComposer<>)
        );
}
