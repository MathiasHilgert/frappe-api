using Frappe.Hosting.Defaults.Internal;
using Frappe.Hosting.Defaults.Internal.Http;
using Frappe.Hosting.Defaults.Internal.Http.OpenApi;
using Frappe.Hosting.Defaults.Internal.Tenancy;
using Frappe.Platform.Blobs;
using Frappe.Platform.Caching;
using Frappe.Platform.FeatureFlags;
using Frappe.Platform.Messaging.Nats;
using Frappe.Platform.Notifications;
using Frappe.Platform.Persistence;
using Frappe.Platform.Scheduling.Quartz;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults;

public static class FrappeDefaultsExtensions
{
    /// <summary>
    /// Longer than the 25 seconds in-flight messages get to finish, so the host never cuts its own drain short.
    /// The orchestrator's stop grace period must in turn be longer than this.
    /// </summary>
    public static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Everything every host shares, and what only this host's role runs: telemetry, health, validated options,
    /// HTTP resilience, graceful shutdown, the trigger pipeline and persistence.
    /// </summary>
    public static IHostApplicationBuilder AddFrappeDefaults(this IHostApplicationBuilder builder, HostRole role)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // A service that cannot be built fails the start, not the first request that needs it. The Migrator runs no use
        // case: the modules register theirs in it too, and what they need, such as the cache, is not there.
        builder.ConfigureContainer(
            new DefaultServiceProviderFactory(
                new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = role != HostRole.Migrator }
            )
        );
        builder.Services.AddSingleton(new HostIdentity(role));
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = ShutdownTimeout);
        builder.Services.AddHostedService<RequiredDependenciesCheck>();
        builder.AddFrappeTelemetry(role);
        builder.Services.ConfigureHttpClientDefaults(http => http.AddStandardResilienceHandler());
        builder.Services.AddSingleton<IPostConfigureOptions<HttpClientFactoryOptions>, SingleAttemptClients>();
        builder.Services.AddFrappeTriggers();
        builder
            .Services.AddOptions<LocalizationOptions>()
            .Bind(builder.Configuration.GetSection(LocalizationOptions.Section))
            .ValidateOnStart();
        builder.Services.AddFrappePersistence(builder.Configuration);

        if (role == HostRole.Migrator)
        {
            builder.Services.AddFrappeMigrator(builder.Configuration);
            return builder;
        }

        // Runtime hosts read and write personal data, so they refuse to start without its keys.
        builder.Services.AddOptions<PersonalDataOptions>().ValidateOnStart();
        builder.Services.AddFrappeDataProtection();
        builder.Services.AddFrappeCaching(builder.Configuration);
        builder.Services.AddFrappeFeatureFlags();
        builder.Services.AddFrappeBlobs(builder.Configuration);
        builder.Services.AddFrappeHealth();
        builder.AddFrappeDevelopment();

        // The Api stores webhook payloads and the Worker reads them: both refuse to start without their key.
        if (role is HostRole.Api or HostRole.Worker)
            builder.Services.AddOptions<WebhookOptions>().ValidateOnStart();

        if (role == HostRole.Worker)
        {
            builder.Services.AddFrappeMessagingRuntime(builder.Configuration);
            builder.Services.AddFrappeNotifications(builder.Configuration);
        }

        if (role == HostRole.Jobs)
            builder.AddFrappeJobs();

        if (role == HostRole.Api)
            builder.Services.AddFrappeApi(builder.Configuration);

        return builder;
    }

    /// <summary>
    /// The Api host's request pipeline: errors as Problem Details, HTTPS, security headers, CORS and rate limits,
    /// then the endpoints of every module.
    /// </summary>
    public static WebApplication MapFrappe(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (app.Services.GetRequiredService<HostIdentity>().Role != HostRole.Api)
            throw new InvalidOperationException("Only the Api host maps endpoints.");

        // Fails the start on a wildcard origin, before the first request could be answered with it.
        _ = app.Services.GetRequiredService<IOptions<ApiOptions>>().Value;
        app.UseFrappeApi();
        app.MapModuleEndpoints();
        app.MapWebhookEndpoints();
        app.MapApiDescription();
        return app;
    }

    /// <summary>The clock, what whoever runs the platform does by hand, and the role that looks after the audit.</summary>
    private static void AddFrappeJobs(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHostedService<TenantDirectoryCheck>();
        builder.Services.AddFrappeScheduler(builder.Configuration);
        builder.Services.AddOptions<AuditorOptions>().ValidateOnStart();
        builder.Services.AddOptions<AuditSealOptions>().ValidateOnStart();
        builder.Services.AddScoped<OperatorOutput>();
        builder.Services.AddScoped<IOperatorOutput>(provider => provider.GetRequiredService<OperatorOutput>());
    }
}
