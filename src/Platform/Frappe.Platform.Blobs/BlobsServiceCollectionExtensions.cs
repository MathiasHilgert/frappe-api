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
    /// Registers the S3-compatible store of the records of the platform. A host works without it. The files of the tenants
    /// are of the module Media, which has a store of its own.
    /// </summary>
    public static IServiceCollection AddFrappeBlobs(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<BlobOptions>().Bind(configuration.GetSection(BlobOptions.Section)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<BlobOptions>, BlobOptionsValidator>());
        services.TryAddSingleton<S3Clients>();
        services.TryAddSingleton<IRecordStore, S3RecordStore>();
        services.AddDependency<BlobStoreHealthCheck>("blob-store", Criticality.Degradable, typeof(IRecordStore));
        return services;
    }
}
