using Frappe.Audit.Application.Entries;
using Frappe.Audit.Infrastructure.Persistence;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Audit.Infrastructure;

public sealed class AuditModule : IModule
{
    public string Name => "audit";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<AuditDbContext>();
        module.Services.TryAddScoped<EntryPresenter>();
    }
}
