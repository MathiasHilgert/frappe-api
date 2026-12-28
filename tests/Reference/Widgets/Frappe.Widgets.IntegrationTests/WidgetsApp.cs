using Frappe.Media.Infrastructure;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Webhooks;
using Frappe.Platform.Modules;
using Frappe.Platform.Notifications;
using Frappe.Translations.Infrastructure;
using Frappe.Widgets.Application.Materials.ListMaterials;
using Frappe.Widgets.Infrastructure;
using Frappe.Widgets.Infrastructure.Persistence.Ledger;
using Frappe.Widgets.Infrastructure.Persistence.Materials;
using Frappe.Widgets.Infrastructure.Persistence.Widgets;
using Frappe.Widgets.IntegrationTests.Calibrator;
using Frappe.Widgets.IntegrationTests.Deliveries;
using Frappe.Widgets.IntegrationTests.Members;
using Frappe.Widgets.IntegrationTests.Notifications;
using Frappe.Widgets.IntegrationTests.Workshops;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TUnit.Core.Interfaces;

namespace Frappe.Widgets.IntegrationTests;

public class WidgetsApp()
    : FrappeApp([new WidgetsModule(), new TranslationsModule(), new MediaModule()]),
        IAsyncInitializer
{
    /// <summary>The secret the fictitious provider signs its webhooks with.</summary>
    internal const string AcmeSecret = "acme-signing-secret";

    /// <summary>Makes the ledger throw for one tenant, the way a dependency fails without a domain error.</summary>
    internal LedgerFaults LedgerFaults { get; } = new();

    /// <summary>Holds or breaks one tenant's request in the middle of its handler.</summary>
    internal WidgetGate Gate { get; } = new();

    /// <summary>The provider that calibrates widgets.</summary>
    internal CalibratorServer Calibrator { get; } = new();

    /// <summary>The tenant each read of the global catalogue ran in.</summary>
    internal MaterialReads MaterialReads { get; } = new();

    /// <summary>The provider that translates.</summary>
    internal TranslatorServer Translator { get; } = new();

    /// <summary>Who prepares the photos.</summary>
    internal PictureWorker Pictures { get; } = new();

    /// <summary>The workshops the tests opened, and what the platform asked about them.</summary>
    internal WorkshopWatch Workshops { get; } = new();

    /// <summary>What the platform asked about each person of a request.</summary>
    internal MembershipWatch Members { get; } = new();

    internal GatewayCrashes GatewayCrashes { get; } = new();

    internal ChannelCrashes ChannelCrashes { get; } = new();

    public Task InitializeAsync() => StartAsync();

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        settings["Widgets:Acme:WebhookSecret"] = AcmeSecret;
        settings["Widgets:Calibrator:BaseAddress"] = "https://calibrator.test/";
        settings["Widgets:Calibrator:ApiKey"] = CalibratorServer.ApiKey;
        settings["Translations:DeepL:BaseAddress"] = "https://translator.test/";
        settings["Translations:DeepL:ApiKey"] = "translator-key";
        // The tests ask for more in a moment than an account may.
        settings["Translations:DeepL:Calls"] = "100000";
        // Nothing is translated on its own until a test delivers the alarm.
        settings["Translations:Quiet"] = "01:00:00";
    }

    protected override void Configure(IServiceCollection services)
    {
        services.AddSingleton(LedgerFaults);
        services.AddSingleton(Gate);
        AddWorkshops(services);
        services.AddScoped<IWebhookTranslator, UnserializableTranslator>();
        services.AddScoped<IWebhookTranslator, GlobalTranslator>();
        services.AddScoped<WidgetRepository>();
        services.Replace(ServiceDescriptor.Scoped<IWidgetRepository, GatedWidgetRepository>());
        services.AddSingleton(MaterialReads);
        services.AddScoped<ListMaterialsQueryService>();
        services.Replace(ServiceDescriptor.Scoped<IListMaterialsQueryService, WatchedMaterialsQueryService>());
        services.AddScoped<LedgerRepository>();
        services.Replace(ServiceDescriptor.Scoped<ILedgerRepository, FlakyLedgerRepository>());
        services
            .AddHttpClient(nameof(ICalibrationGateway))
            .ConfigurePrimaryHttpMessageHandler(() => new CalibratorServer.Wire(Calibrator));
        services.AddHttpClient("ITranslationProvider").ConfigurePrimaryHttpMessageHandler(() => Translator.Connect());
        services.AddHttpClient("IPicturePreparer").ConfigurePrimaryHttpMessageHandler(() => Pictures.Connect());
        var gateway = services
            .Last(service => service.ServiceType == typeof(ICalibrationGateway))
            .ImplementationFactory!;
        services.Replace(
            ServiceDescriptor.Transient<ICalibrationGateway>(provider => new CrashingCalibrationGateway(
                (ICalibrationGateway)gateway(provider),
                GatewayCrashes
            ))
        );
        if (services.LastOrDefault(service => service.ServiceType == typeof(INotificationChannel)) is { } channel)
        {
            services.Replace(
                ServiceDescriptor.Transient<INotificationChannel>(provider => new CrashingChannel(
                    (INotificationChannel)channel.ImplementationFactory!(provider),
                    ChannelCrashes
                ))
            );
        }
    }

    protected override void ConfigureApi(IServiceCollection services)
    {
        var authorizer = services.Last(service => service.ServiceType == typeof(IAuthorizer)).ImplementationType!;
        services.AddSingleton<IAuthorizer>(provider => new WatchedAuthorizer(
            (IAuthorizer)ActivatorUtilities.CreateInstance(provider, authorizer),
            Members
        ));
    }

    /// <summary>A use case of the tests alone, in the module of the reference.</summary>
    private void AddWorkshops(IServiceCollection services) =>
        services
            .AddSingleton(new ModuleDescriptor("widgets", [typeof(OpenWorkshopEndpoint).Assembly]))
            .AddSingleton(Workshops)
            .AddScoped<IWorkshops, WorkshopTenants>()
            .AddScoped<ICommandHandler<OpenWorkshop, Result<WidgetId>>, OpenWorkshopHandler>()
            .AddScoped<ICommandHandler<AcceptDelivery, Result<Guid>>, AcceptDeliveryHandler>();
}
