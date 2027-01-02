using Frappe.Businesses.Application.Businesses;
using Frappe.Businesses.Application.Businesses.CreateBusiness;
using Frappe.Businesses.Application.Invitations;
using Frappe.Businesses.Application.Logos;
using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Application.Types;
using Frappe.Businesses.Infrastructure.Closing;
using Frappe.Businesses.Infrastructure.Invitations;
using Frappe.Businesses.Infrastructure.Persistence;
using Frappe.Businesses.Infrastructure.Persistence.Businesses;
using Frappe.Businesses.Infrastructure.Persistence.Creations;
using Frappe.Businesses.Infrastructure.Persistence.Types;
using Frappe.Businesses.Infrastructure.Tenancy;
using Frappe.Businesses.Infrastructure.Transfers;
using Frappe.Businesses.Infrastructure.Translations;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Businesses.Infrastructure;

/// <summary>The businesses, which are the tenants of the platform, and who owns each one.</summary>
public sealed class BusinessesModule : IModule
{
    public string Name => "businesses";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<BusinessesDbContext>().LinksToConsole().ProvesAddresses<InvitationProof>();
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<BusinessesOptions>, BusinessesOptionsValidator>()
        );
        module
            .Services.AddOptions<BusinessesOptions>()
            .Bind(module.Configuration.GetSection(BusinessesOptions.Section))
            .ValidateOnStart();
        module.OwnsTenants<BusinessDirectory, OwnerAuthorizer, BusinessLocales>();
        module.Services.TryAddScoped<ICreationRepository, CreationRepository>();
        module.Services.TryAddScoped<IOldCreationRequests, OldCreationRequests>();
        module.Services.TryAddScoped<IBusinessReader, BusinessReader>();
        module.Services.TryAddScoped<IBusinessTypes, BusinessTypes>();
        module.Services.TryAddScoped<IInvitationReader, InvitationReader>();
        module.Services.TryAddScoped<IDueBusinesses, DueBusinesses>();
        module.Services.TryAddScoped<InvitedCaller>();
        module.Services.TryAddScoped<OwnerMails>();
        module.Services.TryAddScoped<IMailedBusinesses, MailedBusinesses>();
        module.Services.TryAddSingleton<IConsoleLinks, ConsoleLinks>();
        module.Services.TryAddScoped<IInvitationAllowance, InvitationAllowance>();
        module.Services.TryAddScoped<IOfferAllowance, OfferAllowance>();
        module.Services.TryAddScoped<IClosureAllowance, ClosureAllowance>();
        module.Services.TryAddSingleton<IInvitationLinks, KeyedInvitationLinks>();
        module.Services.TryAddScoped<BusinessTypeCatalogue>();
        module.Services.TryAddScoped<ProfileChoices>();
        module.Services.TryAddScoped<CreationTurns>();
        module.Services.TryAddScoped<BusinessLanguage>();
        module.Services.TryAddScoped<BusinessPresenter>();
        module.Services.TryAddScoped<ProfileTranslator>();
        module.Services.TryAddScoped<LogoKeeper>();
        module.Services.TryAddSingleton<ITextContext, TextContext>();
    }
}
