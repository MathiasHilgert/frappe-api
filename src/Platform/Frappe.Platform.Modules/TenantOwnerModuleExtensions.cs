using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Platform.Modules;

public static class TenantOwnerModuleExtensions
{
    /// <summary>
    /// Says that this module keeps the tenants, and gives what the platform asks about them: which there are, who belongs
    /// to each and what language it speaks. They replace the stand-ins of the platform. One module says it, and only once.
    /// </summary>
    /// <param name="module">The module.</param>
    /// <typeparam name="TDirectory">Lists the tenants. Jobs ask it outside of any request, so there is one for the process.</typeparam>
    /// <typeparam name="TAuthorizer">Finds a member and decides what they may do. There is one for the process.</typeparam>
    /// <typeparam name="TLocales">The default language of each tenant.</typeparam>
    public static IModuleBuilder OwnsTenants<TDirectory, TAuthorizer, TLocales>(this IModuleBuilder module)
        where TDirectory : class, ITenantDirectory
        where TAuthorizer : class, IAuthorizer
        where TLocales : class, ITenantLocales
    {
        ArgumentNullException.ThrowIfNull(module);
        var owner = module
            .Services.Select(service =>
                service.ServiceType == typeof(TenantOwner) ? service.ImplementationInstance : null
            )
            .OfType<TenantOwner>()
            .FirstOrDefault();
        if (owner is not null)
        {
            throw new InvalidOperationException(
                $"The module '{module.Name}' says it owns the tenants, and '{owner.Module}' already does."
            );
        }

        module
            .Services.AddSingleton(new TenantOwner(module.Name))
            .Replace(ServiceDescriptor.Singleton<ITenantDirectory, TDirectory>())
            .Replace(ServiceDescriptor.Singleton<IAuthorizer, TAuthorizer>())
            .Replace(ServiceDescriptor.Scoped<ITenantLocales, TLocales>());
        return module;
    }
}
