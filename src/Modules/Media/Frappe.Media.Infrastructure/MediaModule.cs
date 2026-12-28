using Frappe.Media.Application;
using Frappe.Media.Application.Erasures.EraseFiles;
using Frappe.Media.Application.Ports;
using Frappe.Media.Infrastructure.Persistence;
using Frappe.Media.Infrastructure.Store;
using Frappe.Media.Infrastructure.Worker;
using Frappe.Platform.Dependencies;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Media.Infrastructure;

/// <summary>The pictures of the businesses: the one door they come in by, and the only place that knows where they are.</summary>
public sealed class MediaModule : IModule
{
    public string Name => "media";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<MediaDbContext>();
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<MediaOptions>, MediaOptionsValidator>()
        );
        module
            .Services.AddOptions<MediaOptions>()
            .Bind(module.Configuration.GetSection(MediaOptions.Section))
            .ValidateOnStart();
        module.Services.TryAddSingleton(services => new MediaSettings(
            services.GetRequiredService<IOptions<MediaOptions>>().Value.MaxBytes
        ));
        module.Services.TryAddScoped<IPictureAlarm, PictureAlarm>();
        module.Services.TryAddScoped<IPictureAllowance, PictureAllowance>();
        module.Services.AddTenantPart(EraseFilesHandler.Part);
        Store(module);
        Worker(module);
    }

    private static void Store(IModuleBuilder module)
    {
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<StoreOptions>, StoreOptionsValidator>()
        );
        module
            .Services.AddOptions<StoreOptions>()
            .Bind(module.Configuration.GetSection(StoreOptions.Section))
            .ValidateOnStart();
        module.Services.TryAddSingleton<StoreClients>();
        module.Services.TryAddScoped<PictureKeys>();
        module.Services.TryAddScoped<IPictureStore, S3PictureStore>();
        module.Services.TryAddScoped<IPictureAddresses, PublicPictureAddresses>();
        module.Services.AddDependency<StoreHealthCheck>("picture-store", Criticality.Degradable, typeof(IPictureStore));
    }

    // Everything works without the Worker, and a picture waits for it. The message is what asks again, so the call does not;
    // and the secret travels only to the address of the configuration.
    private static void Worker(IModuleBuilder module)
    {
        module.AddGateway<IPicturePreparer, WorkerPicturePreparer, WorkerOptions>(
            WorkerOptions.Section,
            Criticality.Optional
        );
        module
            .Services.AddHttpClient(nameof(IPicturePreparer))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        module.AskOnce<IPicturePreparer>();
    }
}
