using Frappe.Platform.Modules;
using Frappe.Platform.Persistence.Internal;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Platform.Persistence;

public static class ModuleBuilderPersistenceExtensions
{
    /// <summary>
    /// Registers the module's DbContext on the connection of the unit of work, with the module's schema, and the
    /// module's constraint maps and reference data.
    /// </summary>
    public static IModuleBuilder AddDbContext<TContext>(this IModuleBuilder module)
        where TContext : ModuleDbContext
    {
        ArgumentNullException.ThrowIfNull(module);
        var schema = module.Name;
        module.Services.AddSingleton(
            new ModuleDbContextRegistration(schema, typeof(TContext), LoadReferenceDataAsync<TContext>)
        );
        module.Services.AddDbContext<TContext>(
            (services, options) =>
                ModuleDbContextFactory.Configure(
                    options,
                    schema,
                    services.GetRequiredService<UnitOfWorkConnection>().Connection
                ),
            contextLifetime: ServiceLifetime.Scoped,
            optionsLifetime: ServiceLifetime.Scoped
        );

        // The context joins the scope's unit of work the moment it is created.
        module.Services.Replace(
            ServiceDescriptor.Scoped(services =>
            {
                var context = ActivatorUtilities.CreateInstance<TContext>(services);
                services.GetRequiredService<UnitOfWorkConnection>().Enlist(context);
                return context;
            })
        );

        foreach (var map in Implementations<IConstraintErrors>(module))
            module.Services.AddSingleton(typeof(IConstraintErrors), map);

        foreach (var data in Implementations<IReferenceData<TContext>>(module))
            module.Services.AddScoped(typeof(IReferenceData<TContext>), data);

        return module;
    }

    private static IEnumerable<Type> Implementations<TContract>(IModuleBuilder module) =>
        module
            .Assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(TContract).IsAssignableFrom(type));

    private static async Task LoadReferenceDataAsync<TContext>(
        IServiceProvider services,
        ModuleDbContext context,
        CancellationToken cancellationToken
    )
        where TContext : ModuleDbContext
    {
        foreach (var data in services.GetServices<IReferenceData<TContext>>())
            await data.LoadAsync((TContext)context, cancellationToken);
    }
}
