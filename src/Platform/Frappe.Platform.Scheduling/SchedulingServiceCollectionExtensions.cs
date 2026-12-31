using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Platform.Scheduling;

public static class SchedulingServiceCollectionExtensions
{
    /// <summary>
    /// Registers the catalog of jobs, whose per-tenant ones are subscribers. Every host that knows the messages
    /// needs it, so that all of them see the same consumers.
    /// </summary>
    public static IServiceCollection AddFrappeJobs(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<JobCatalog>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ISubscriberSource, JobCatalog>(Catalog));
        return services;
    }

    /// <summary>Registers what runs a tick. Only a host with a clock calls this: it needs the tenant directory.</summary>
    public static IServiceCollection AddFrappeJobLauncher(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddFrappeJobs();
        services.TryAddSingleton(KeptTime.Instance);

        // Through a factory, so that a host with no tenant directory is told so by its startup check and not by the
        // validation of the container.
        services.TryAddSingleton(provider => ActivatorUtilities.CreateInstance<JobLauncher>(provider));
        return services;
    }

    /// <summary>Adds a job of a platform capability.</summary>
    public static IServiceCollection AddPlatformJob<TJob>(this IServiceCollection services)
        where TJob : IJob
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(new PlatformJob(typeof(TJob)));
        return services;
    }

    private static JobCatalog Catalog(IServiceProvider services) => services.GetRequiredService<JobCatalog>();
}
