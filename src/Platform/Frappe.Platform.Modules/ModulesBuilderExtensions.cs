using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Modules.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Frappe.Platform.Modules;

public static class ModulesBuilderExtensions
{
    /// <summary>Loads every module of the explicit list into a host.</summary>
    public static IHostApplicationBuilder AddModules(this IHostApplicationBuilder builder, IEnumerable<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddModules(builder.Configuration, modules);
        return builder;
    }

    /// <summary>Loads every module of the explicit list into a service collection.</summary>
    public static IServiceCollection AddModules(
        this IServiceCollection services,
        IConfiguration configuration,
        IEnumerable<IModule> modules
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(modules);

        services.TryAddSingleton<IPermissionCatalog, PermissionCatalog>();
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (var module in modules)
        {
            if (!names.Add(module.Name))
                throw new InvalidOperationException($"The module '{module.Name}' is listed twice.");

            var builder = new ModuleBuilder(module.Name, services, configuration, ModuleAssemblies.Of(module));
            module.Register(builder);
            ModuleScanner.Register(builder);
            services.AddSingleton(new ModuleDescriptor(module.Name, builder.Assemblies));
        }

        return services;
    }
}
