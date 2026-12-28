using Frappe.Audit.Application.Entries;
using Frappe.Audit.Application.Erasures.EraseTenants;
using Frappe.Audit.Application.Seals;
using Frappe.Audit.Infrastructure.Persistence;
using Frappe.Audit.Infrastructure.Retention;
using Frappe.Audit.Infrastructure.Seals;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Audit.Infrastructure;

public sealed class AuditModule : IModule
{
    public string Name => "audit";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<AuditDbContext>();
        module.Services.TryAddScoped<EntryPresenter>();
        module.Services.TryAddScoped<SealCopier>();
        module.Services.TryAddScoped<SealCheck>();
        module.Services.AddTenantPart(EraseTenantsHandler.Part);

        // Validated when first read, not on start: only the Jobs host seals, and it is told where.
        module.Services.AddOptions<SealCopyOptions>().Bind(module.Configuration.GetSection(SealCopyOptions.Section));
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<SealCopyOptions>, SealCopyOptionsValidator>()
        );
        module
            .Services.AddOptions<RetentionOptions>()
            .Bind(module.Configuration.GetSection(RetentionOptions.Section))
            .ValidateOnStart();
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<RetentionOptions>, RetentionOptionsValidator>()
        );
        module.Services.TryAddSingleton(services =>
            services.GetRequiredService<IOptions<RetentionOptions>>().Value.ToPolicy()
        );
    }
}
