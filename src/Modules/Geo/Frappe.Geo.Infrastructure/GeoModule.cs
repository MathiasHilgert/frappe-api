using Frappe.Geo.Infrastructure.Persistence;
using Frappe.Geo.Infrastructure.Persistence.Catalogue;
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
    }
}
