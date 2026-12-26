using Frappe.Platform.Dependencies.Internal;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Platform.Dependencies;

public static class DependencyServiceCollectionExtensions
{
    /// <summary>The tag of every dependency's health check: readiness runs these, liveness runs none.</summary>
    public const string ReadinessTag = "ready";

    // Less than what a container's probe waits, so it hears that a dependency is down instead of giving up. One that is
    // degradable leaves the host in rotation, and a probe that gave up would take it out.
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(2);

    // What an optional dependency answers changes nothing of readiness, so a probe does not wait long for it: a
    // probe that gives up first would take a healthy host out of rotation.
    private static readonly TimeSpan OptionalCheckTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Declares a dependency of an adapter: a name, a health check and a criticality. Readiness reflects it, and
    /// a message that names <paramref name="port"/> with <c>[Requires&lt;T&gt;]</c> fails fast while it is down.
    /// </summary>
    public static IServiceCollection AddDependency<TCheck>(
        this IServiceCollection services,
        string name,
        Criticality criticality,
        Type? port = null
    )
        where TCheck : class, IHealthCheck
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var registration = new DependencyRegistration(name, criticality, port);
        var known = services.Any(descriptor =>
            descriptor.ImplementationInstance is DependencyRegistration other
            && string.Equals(other.Name, name, StringComparison.Ordinal)
        );
        if (known)
            return services;

        services.AddSingleton(registration);
        services.TryAddSingleton<DependencyStatus>();
        services.TryAddSingleton<TCheck>();
        services.Replace(ServiceDescriptor.Singleton<IDependencyHealth, KnownDependencyHealth>());
        services
            .AddHealthChecks()
            .Add(
                new HealthCheckRegistration(
                    name,
                    provider => new DependencyHealthCheck(
                        registration,
                        provider.GetRequiredService<TCheck>(),
                        provider.GetRequiredService<DependencyStatus>()
                    ),
                    failureStatus: null,
                    tags: [ReadinessTag]
                )
                {
                    Timeout = criticality == Criticality.Optional ? OptionalCheckTimeout : CheckTimeout,
                }
            );
        return services;
    }
}
