using Frappe.Platform.Dependencies;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Frappe.Translations.Application;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Application.Texts;
using Frappe.Translations.Infrastructure.DeepL;
using Frappe.Translations.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Translations.Infrastructure;

public sealed class TranslationsModule : IModule
{
    public string Name => "translations";

    public void Register(IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.AddDbContext<TranslationsDbContext>();
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<TranslationsOptions>, TranslationsOptionsValidator>()
        );
        module
            .Services.AddOptions<TranslationsOptions>()
            .Bind(module.Configuration.GetSection(TranslationsOptions.Section))
            .ValidateOnStart();
        module.Services.TryAddSingleton(services =>
        {
            var options = services.GetRequiredService<IOptions<TranslationsOptions>>().Value;
            return new TranslationSettings(
                options.Remembered,
                options.Patience,
                new(options.MostTexts, options.MostBytes),
                new(options.Quiet, options.Life, options.Lease)
            );
        });
        module.Services.TryAddScoped<TranslationDesk>();
        module.Services.TryAddScoped<IRequestAlarm, RequestAlarm>();
        DeepL(module);
    }

    // Everything works without translations, so DeepL holds nothing back. Each call is paid by the letter, so it is asked
    // once: whatever asks again on its own would pay twice for one text. The key travels only to the configured address.
    private static void DeepL(IModuleBuilder module)
    {
        module.AddGateway<ITranslationProvider, DeepLGateway, DeepLOptions>(DeepLOptions.Section, Criticality.Optional);
        module.Services.PostConfigure<DeepLOptions>(options => options.CompleteAddress());
        module
            .Services.AddHttpClient(nameof(ITranslationProvider))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        module.AskOnce<ITranslationProvider>();
        module.Services.TryAddScoped<ICallAllowance, DeepLAllowance>();
    }
}
