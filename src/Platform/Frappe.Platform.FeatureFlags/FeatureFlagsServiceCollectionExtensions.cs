using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Platform.FeatureFlags.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenFeature;

namespace Frappe.Platform.FeatureFlags;

public static class FeatureFlagsServiceCollectionExtensions
{
    /// <summary>Registers feature flags through OpenFeature. They need the cache and the persistence capability.</summary>
    public static IServiceCollection AddFrappeFeatureFlags(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddLogging();
        services.TryAddSingleton<FeatureProvider, TenantFlagProvider>();
        services.TryAddSingleton<FlagClient>();
        services.TryAddScoped<IFeatureFlags, OpenFeatureFlags>();
        return services;
    }
}
