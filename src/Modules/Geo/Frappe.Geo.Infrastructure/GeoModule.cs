using Frappe.Geo.Application.Holidays.RefreshHolidays;
using Frappe.Geo.Application.Ports;
using Frappe.Geo.Infrastructure.Holidays.Official;
using Frappe.Geo.Infrastructure.Persistence;
using Frappe.Geo.Infrastructure.Persistence.Catalogue;
using Frappe.Platform.Dependencies;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
    }
}
