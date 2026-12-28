using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Application.Types;
using Frappe.Businesses.Infrastructure.Persistence;
using Frappe.Businesses.Infrastructure.Persistence.Businesses;
using Frappe.Businesses.Infrastructure.Persistence.Creations;
using Frappe.Businesses.Infrastructure.Persistence.Types;
using Frappe.Businesses.Infrastructure.Tenancy;
using Frappe.Businesses.Infrastructure.Translations;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Businesses.Infrastructure;

/// <summary>The businesses, which are the tenants of the platform, and who owns each one.</summary>
public sealed class BusinessesModule : IModule
{
    public string Name => "businesses";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<BusinessesDbContext>();
        module.OwnsTenants<BusinessDirectory, OwnerAuthorizer, BusinessLocales>();
        module.Services.TryAddScoped<ICreationRepository, CreationRepository>();
        module.Services.TryAddScoped<IOldCreationRequests, OldCreationRequests>();
        module.Services.TryAddScoped<IBusinessReader, BusinessReader>();
        module.Services.TryAddScoped<IBusinessTypes, BusinessTypes>();
        module.Services.TryAddScoped<BusinessTypeCatalogue>();
        module.Services.TryAddScoped<BusinessPresenter>();
        module.Services.TryAddScoped<ProfileTranslator>();
        module.Services.TryAddSingleton<ITextContext, TextContext>();
    }
}
