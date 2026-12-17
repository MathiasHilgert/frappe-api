using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Dependencies;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Hosting;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>
/// Fails the start when a message names a port with <c>[Requires&lt;T&gt;]</c> that no adapter registered as a
/// dependency, because the pipeline could never know whether it is down; or when a port with external side effects
/// has no registered gateway, because its calls would have no validated settings, resilience or health check.
/// </summary>
internal sealed class RequiredDependenciesCheck(
    IEnumerable<ModuleDescriptor> modules,
    IEnumerable<DependencyRegistration> dependencies
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var known = dependencies.Select(dependency => dependency.Port).OfType<Type>().ToHashSet();
        var missing = modules
            .SelectMany(module => module.Assemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(message => Required(message).Select(port => (Message: message, Port: port)))
            .FirstOrDefault(required => !known.Contains(required.Port));

        if (missing != default)
        {
            throw new InvalidOperationException(
                $"{missing.Message.FullName} requires {missing.Port.Name}, which no adapter registered as a dependency. "
                    + "Register it with AddGateway, or with AddDependency naming the port."
            );
        }

        var gateway = modules
            .SelectMany(module => module.Assemblies)
            .SelectMany(assembly => assembly.GetTypes())
            .FirstOrDefault(port => port.IsInterface && HasSideEffect(port) && !known.Contains(port));
        if (gateway is not null)
        {
            throw new InvalidOperationException(
                $"{gateway.FullName} has external side effects and no gateway is registered for it. "
                    + "Register its adapter with AddGateway."
            );
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static bool HasSideEffect(Type port) =>
        port.GetMethods().Any(method => method.IsDefined(typeof(SideEffectAttribute), inherit: false));

    private static IEnumerable<Type> Required(Type message) =>
        message
            .GetCustomAttributes(inherit: false)
            .Select(attribute => attribute.GetType())
            .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(RequiresAttribute<>))
            .Select(type => type.GetGenericArguments()[0]);
}
