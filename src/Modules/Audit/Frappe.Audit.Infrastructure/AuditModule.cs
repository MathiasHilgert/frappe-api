using Frappe.Audit.Application.Entries;
using Frappe.Audit.Infrastructure.Persistence;
using Frappe.Audit.Infrastructure.Retention;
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
