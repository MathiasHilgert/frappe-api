using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Blobs.Internal;
using Frappe.Platform.Dependencies;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Blobs;

public static class BlobsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the S3-compatible blob store. A host works without it; a message that needs it says so with
    /// <c>[Requires&lt;IBlobStore&gt;]</c> and fails fast while it is down.
    /// </summary>
    public static IServiceCollection AddFrappeBlobs(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<BlobOptions>().Bind(configuration.GetSection(BlobOptions.Section)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<BlobOptions>, BlobOptionsValidator>());
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<S3Clients>();
        services.TryAddScoped<IBlobStore, S3BlobStore>();
        services.TryAddSingleton<IRecordStore, S3RecordStore>();
        services.AddDependency<BlobStoreHealthCheck>("blob-store", Criticality.Degradable, typeof(IBlobStore));
        return services;
    }
}
