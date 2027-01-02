using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Caching.Internal;
using Frappe.Platform.Dependencies;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.Backplane.StackExchangeRedis;
using ZiggyCreatures.Caching.Fusion.Serialization.SystemTextJson;

namespace Frappe.Platform.Caching;

public static class CachingServiceCollectionExtensions
{
    /// <summary>
    /// Registers the platform's cache: the replica's memory first, then Valkey, and a channel that tells every
    /// replica what was dropped. Valkey is optional: without it each replica caches on its own. The windows and
    /// the counters every replica counts in live there too.
    /// </summary>
    public static IServiceCollection AddFrappeCaching(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<CacheOptions>().Bind(configuration.GetSection(CacheOptions.Section)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<CacheOptions>, CacheOptionsValidator>());
        services.TryAddSingleton(KeptTime.Instance);
        services.TryAddSingleton<ValkeyConnection>();
        services.TryAddScoped<ICache, SharedCache>();
        services.TryAddSingleton<IContentMemory, ContentMemory>();
        services.TryAddSingleton<ISharedWindows, ValkeySharedWindows>();
        services.TryAddSingleton<ISharedCounters, ValkeySharedCounters>();
        services.AddDependency<ValkeyHealthCheck>("valkey", Criticality.Optional, typeof(ICache));

        services
            .AddFusionCache()
            .WithOptions(cache =>
            {
                cache.BackplaneChannelPrefix = "frappe:cache";

                // After a failure the replica stops asking Valkey for a moment instead of failing request by request.
                cache.DistributedCacheCircuitBreakerDuration = TimeSpan.FromSeconds(5);
                cache.BackplaneCircuitBreakerDuration = TimeSpan.FromSeconds(5);
            })
            .WithDefaultEntryOptions(entry =>
            {
                // A value another version of the code wrote, and this one cannot read, is a miss.
                entry.ReThrowSerializationExceptions = false;
            })
            .WithSerializer(
                new FusionCacheSystemTextJsonSerializer(
                    new JsonSerializerOptions(JsonSerializerDefaults.Web)
                    {
                        // A tuple keeps its values in fields: without them it is written empty and read empty.
                        IncludeFields = true,
                        RespectNullableAnnotations = true,
                        RespectRequiredConstructorParameters = true,
                    }
                )
            )
            .WithDistributedCache(provider => new ValkeyDistributedCache(
                provider.GetRequiredService<ValkeyConnection>(),
                provider.GetRequiredService<TimeProvider>()
            ))
            .WithBackplane(provider => new RedisBackplane(
                new RedisBackplaneOptions
                {
                    ConnectionMultiplexerFactory = provider.GetRequiredService<ValkeyConnection>().MultiplexerAsync,
                }
            ))
            .AsHybridCache();
        return services;
    }
}
