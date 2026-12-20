using Frappe.Geo.Application.Addresses;
using Frappe.Geo.Application.Holidays.RefreshHolidays;
using Frappe.Geo.Application.Ports;
using Frappe.Geo.Infrastructure.Addresses;
using Frappe.Geo.Infrastructure.Addresses.Georef;
using Frappe.Geo.Infrastructure.Addresses.Google;
using Frappe.Geo.Infrastructure.Holidays.Official;
using Frappe.Geo.Infrastructure.Persistence;
using Frappe.Geo.Infrastructure.Persistence.Catalogue;
using Frappe.Platform.Dependencies;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Geo.Infrastructure;

public sealed class GeoModule : IModule
{
    public string Name => "geo";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<GeoDbContext>();
        module.Services.TryAddEnumerable(ServiceDescriptor.Singleton<ICatalogueFiles, EmbeddedCatalogueFiles>());
        module.Services.TryAddScoped<CatalogueReader>();
        module.Services.TryAddScoped<CalendarRefresher>();
        module.Services.TryAddSingleton<OfficialFileCache>();
        module.AddGateway<IOfficialHolidays, OfficialHolidaysGateway, OfficialHolidaysOptions>(
            OfficialHolidaysOptions.Section,
            Criticality.Degradable
        );

        // The official file is read from its configured address only: a redirect is a fault of the source, not a move.
        module
            .Services.AddHttpClient(nameof(IOfficialHolidays))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        Addresses(module);
    }

    // Each provider is a gateway of its own, and all of them answer to one port: a country names, in configuration,
    // the ones it uses. With none of them reachable the form still works, so none of them holds readiness back.
    private static void Addresses(IModuleBuilder module)
    {
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<AddressOptions>, AddressOptionsValidator>()
        );
        module
            .Services.AddOptions<AddressOptions>()
            .Bind(module.Configuration.GetSection(AddressOptions.Section))
            .ValidateOnStart();
        module.AddGateway<IGoogleAddresses, GoogleAddressesGateway, GoogleAddressesOptions>(
            GoogleAddressesOptions.Section,
            Criticality.Optional
        );
        module.AddGateway<IGeorefAddresses, GeorefAddressesGateway, GeorefAddressesOptions>(
            GeorefAddressesOptions.Section,
            Criticality.Optional
        );

        // A key and an address travel only to the configured address: a redirect would take them somewhere else.
        // And a provider is asked once. Every call is counted against the cap of its day before it leaves, so
        // whatever asks again on its own would spend calls nobody counted; the next provider is the second try.
        // What stays is the breaker, which stops calling a provider that keeps failing.
        foreach (var port in new[] { nameof(IGoogleAddresses), nameof(IGeorefAddresses) })
            module
                .Services.AddHttpClient(port)
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        module.AskOnce<IGoogleAddresses>().AskOnce<IGeorefAddresses>();

        module.Services.AddTransient<IAddressProvider>(services => services.GetRequiredService<IGoogleAddresses>());
        module.Services.AddTransient<IAddressProvider>(services => services.GetRequiredService<IGeorefAddresses>());
        module.Services.TryAddScoped<IAddressProviders, AddressProviders>();
        module.Services.TryAddScoped<AddressDesk>();
    }
}
