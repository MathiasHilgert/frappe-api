using Frappe.Identity.Infrastructure.Persistence;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;

namespace Frappe.Identity.Infrastructure;

public sealed class IdentityModule : IModule
{
    public string Name => "identity";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<IdentityDbContext>();
    }
}
