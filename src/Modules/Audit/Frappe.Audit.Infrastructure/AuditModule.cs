using Frappe.Audit.Application.Entries;
using Frappe.Audit.Application.Erasures.EraseTenants;
using Frappe.Audit.Application.Ports;
using Frappe.Audit.Application.Seals;
using Frappe.Audit.Infrastructure.Persistence;
using Frappe.Audit.Infrastructure.Retention;
using Frappe.Audit.Infrastructure.Seals;
using Frappe.Platform.Dependencies;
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

        Seals(module);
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

    // Only the host that seals is told anything of the seals, the key they are signed with among it. That one refuses to
    // start with less than all of it, and says whether the store is there. In any other, reading the settings fails.
    private static void Seals(IModuleBuilder module)
    {
        var section = module.Configuration.GetSection(SealCopyOptions.Section);
        var options = module.Services.AddOptions<SealCopyOptions>().Bind(section);
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<SealCopyOptions>, SealCopyOptionsValidator>()
        );
        module.Services.TryAddSingleton<SealStore>();
        if (section.GetChildren().All(setting => string.IsNullOrEmpty(setting.Value)))
            return;

        options.ValidateOnStart();
        module.Services.AddDependency<SealStoreHealthCheck>("seal-store", Criticality.Degradable, typeof(ISealCopies));
    }
}
