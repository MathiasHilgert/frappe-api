using Frappe.Branches.Infrastructure.Persistence;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;

namespace Frappe.Branches.Infrastructure;

public sealed class BranchesModule : IModule
{
    public string Name => "branches";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<BranchesDbContext>();
    }
}
