using Frappe.Hosting.Defaults.Internal.Identity;
using Frappe.Hosting.Defaults.Internal.Tenancy;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>What stands in, on a development machine, for modules that do not exist yet.</summary>
internal static class DevelopmentSetup
{
    public static void AddFrappeDevelopment(this IHostApplicationBuilder builder)
    {
        builder
            .Services.AddOptions<DevelopmentOptions>()
            .Bind(builder.Configuration.GetSection(DevelopmentOptions.Section))
            .ValidateOnStart();
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<DevelopmentOptions>, DevelopmentOptionsValidator>()
        );

        // Registered before the modules, so the module that owns tenants replaces it by registering its own.
        if (builder.Environment.IsDevelopment())
        {
            builder.Services.AddSingleton<ITenantDirectory>(services => new InMemoryTenantDirectory(
                services.GetRequiredService<IOptions<DevelopmentOptions>>().Value.Tenants
            ));
        }
    }
}
