using Frappe.Identity.Application.Codes;
using Frappe.Identity.Application.Passwords;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Infrastructure.Codes;
using Frappe.Identity.Infrastructure.Passwords;
using Frappe.Identity.Infrastructure.Persistence;
using Frappe.Identity.Infrastructure.Sessions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Dependencies;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

public sealed class IdentityModule : IModule
{
    public string Name => "identity";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<IdentityDbContext>().LinksToConsole();
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<IdentityOptions>, IdentityOptionsValidator>()
        );
        module
            .Services.AddOptions<IdentityOptions>()
            .Bind(module.Configuration.GetSection(IdentityOptions.Section))
            .ValidateOnStart();
        module.Services.TryAddSingleton<ICodes, KeyedCodes>();
        module.Services.TryAddScoped<ICodeAllowance, CodeAllowance>();
        module.Services.TryAddScoped<ICodeFailures, CodeFailures>();
        module.Services.TryAddScoped<CodeTries>();
        module.Services.TryAddScoped<ChosenPasswords>();
        module.Services.TryAddScoped<SessionOpener>();
        module.Services.TryAddScoped<ISignInFailures, SignInFailures>();
        module.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IAuthenticator, SessionAuthenticator>());
        module.Services.TryAddSingleton<IConsoleLinks, ConsoleLinks>();
        module.Services.TryAddSingleton<ISupport, Support>();
        module.Services.TryAddScoped<IOldRequests, OldRequests>();
        module.Services.TryAddSingleton<IPasswordHasher, Argon2PasswordHasher>();

        // People register without it, so it holds nothing back. It is asked once: whoever is registering waits for the
        // answer, and a second try would only double the wait.
        module.AddGateway<ILeakedPasswords, LeakedPasswordsGateway, LeakedPasswordsOptions>(
            LeakedPasswordsOptions.Section,
            Criticality.Optional
        );
        module
            .Services.AddHttpClient(nameof(ILeakedPasswords))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        module.AskOnce<ILeakedPasswords>();
    }
}
