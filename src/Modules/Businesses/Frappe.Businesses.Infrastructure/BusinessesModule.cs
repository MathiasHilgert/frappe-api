using Frappe.Businesses.Infrastructure.Persistence;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;

namespace Frappe.Businesses.Infrastructure;

public sealed class BusinessesModule : IModule
{
    public string Name => "businesses";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<BusinessesDbContext>();
    }
}
