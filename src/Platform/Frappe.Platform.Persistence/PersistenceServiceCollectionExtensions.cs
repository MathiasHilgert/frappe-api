using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Dependencies;
using Frappe.Platform.Messaging;
using Frappe.Platform.Messaging.Sagas;
using Frappe.Platform.Persistence.Internal;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Internal.Features;
using Frappe.Platform.Persistence.Internal.Idempotency;
using Frappe.Platform.Persistence.Internal.KeyRing;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Persistence.Internal.Migrations;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Persistence.Internal.Retention;
using Frappe.Platform.Persistence.Internal.Scheduling;
using Frappe.Platform.Persistence.Internal.Tenancy;
using Frappe.Platform.Persistence.Internal.Webhooks;
using Frappe.Platform.Persistence.Migrations;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Frappe.Platform.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    /// <summary>
    /// Registers PostgreSQL persistence for a runtime host: the unit of work of the trigger pipeline, its retry
    /// strategy and the protection of personal data. The host connects as the runtime role.
    /// </summary>
    public static IServiceCollection AddFrappePersistence(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services
            .AddOptions<PersistenceOptions>()
            .Bind(configuration.GetSection(PersistenceOptions.Section))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<PersistenceOptions>, PersistenceOptionsValidator>()
        );

        // Validated when first read, not on start: the Migrator registers persistence and holds no keys.
        services.AddOptions<PersonalDataOptions>().Bind(configuration.GetSection(PersonalDataOptions.Section));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<PersonalDataOptions>, PersonalDataOptionsValidator>()
        );
        services
            .AddOptions<IdempotencyOptions>()
            .Bind(configuration.GetSection(IdempotencyOptions.Section))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<IdempotencyOptions>, IdempotencyOptionsValidator>()
        );
        services.TryAddScoped<IIdempotencyStore, PostgresIdempotencyStore>();
        services.AddWebhooks(configuration);
        services.AddDependency<PostgresHealthCheck>("postgresql", Criticality.Critical);

        services.TryAddSingleton(KeptTime.Instance);
        services.TryAddSingleton(Connections);
        services.TryAddSingleton<PersonalDataProtector>();
        services.TryAddSingleton<ConstraintErrorMap>();
        services.TryAddScoped<UnitOfWorkConnection>();
        services.TryAddScoped<IPersonalLookup, PersonalLookup>();
        services.TryAddSingleton<IPersonalReader, PersonalReader>();
        services.AddFrappeMessaging();
        services.AddJobs();
        services.TryAddSingleton<OutboxComposer>();
        services.AddAudit(configuration);
        services.TryAddScoped<PendingMessages>();
        services.TryAddScoped<IMessageSender>(provider => provider.GetRequiredService<PendingMessages>());
        services.TryAddScoped<IMessageScheduler>(provider => provider.GetRequiredService<PendingMessages>());
        services.TryAddScoped<ISagaStore, EfSagaStore>();
        services.TryAddScoped<IFeatureFlagStore, PostgresFeatureFlagStore>();
        services.TryAddScoped<IInbox, PostgresInbox>();
        services.TryAddScoped<IHighWaterMarks, PostgresHighWaterMarks>();
        services.AddOutboxStore();
        services.TryAddSingleton<IOutboxSignal>(provider => new PostgresOutboxSignal(
            configuration.GetConnectionString("Relay"),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<PostgresOutboxSignal>>()
        ));
        services.Replace(ServiceDescriptor.Singleton<IUnitOfWorkFactory, EfUnitOfWorkFactory>());
        services.Replace(ServiceDescriptor.Singleton<ITriggerRetryStrategy, PostgresRetryStrategy>());
        return services;
    }

    /// <summary>
    /// Keeps the Data Protection key ring in PostgreSQL, so every host and every replica reads what another one
    /// protected. The ring is stored under the master keys of personal data, which are not in the database. It is for
    /// short-lived values only (cookies, antiforgery, short tokens), never for stored data.
    /// </summary>
    public static IServiceCollection AddFrappeDataProtection(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddDbContext<KeyRingDbContext>(
            (provider, options) =>
                options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>()).UseSnakeCaseNamingConvention()
        );
        services
            .AddDataProtection()
            .SetApplicationName(KeyRingDbContext.ApplicationName)
            .PersistKeysToDbContext<KeyRingDbContext>();
        services
            .AddOptions<KeyManagementOptions>()
            .Configure<PersonalDataProtector>((ring, protector) => ring.XmlEncryptor = new KeyRingEncryptor(protector));
        return services;
    }

    /// <summary>
    /// Says that a module keeps something of a tenant out of its tables. It empties it itself: it asks
    /// <see cref="ITenantErasures"/> which tenants are due, and answers. The tables of a module need no part.
    /// </summary>
    public static IServiceCollection AddTenantPart(this IServiceCollection services, string name)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return services.AddSingleton(new TenantPart(name));
    }

    /// <summary>
    /// Registers the schema migrator. Only the Migrator host calls this: it connects as the owner role, which no
    /// runtime host ever uses.
    /// </summary>
    public static IServiceCollection AddFrappeMigrator(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services
            .AddOptions<MigratorOptions>()
            .Bind(configuration.GetSection(MigratorOptions.Section))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<MigratorOptions>, MigratorOptionsValidator>()
        );
        services.TryAddSingleton<ISchemaMigrator, SchemaMigrator>();
        return services;
    }

    private static void AddOutboxStore(this IServiceCollection services)
    {
        services.TryAddSingleton<PostgresOutboxStore>();
        services.TryAddSingleton<IOutboxStore>(provider => new PromptOutboxStore(
            provider.GetRequiredService<PostgresOutboxStore>(),
            provider.GetRequiredService<TimeProvider>()
        ));
    }

    private static void AddWebhooks(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<WebhookOptions>().Bind(configuration.GetSection(WebhookOptions.Section));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<WebhookOptions>, WebhookOptionsValidator>()
        );
        services.TryAddSingleton<WebhookPayloadProtector>();
        services.TryAddScoped<IWebhookInbox, PostgresWebhookInbox>();
        services.TryAddSingleton<PostgresWebhookStore>();
        services.TryAddSingleton<IWebhookStore>(provider => new PromptWebhookStore(
            provider.GetRequiredService<PostgresWebhookStore>(),
            provider.GetRequiredService<TimeProvider>()
        ));
    }

    private static void AddAudit(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<AuditRepetitionOptions>()
            .Bind(configuration.GetSection(AuditRepetitionOptions.Section))
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<AuditRepetitionOptions>, AuditRepetitionOptionsValidator>()
        );
        services.TryAddScoped<AuditTrail>();
        services.TryAddSingleton<AuditWriter>();
        services.TryAddSingleton<AuditStore>();
        services.TryAddSingleton<IAuditTallies, PostgresAuditTallies>();
        services.TryAddSingleton<AuditRepetitions>();
        services.TryAddSingleton<IAuditRecorder, AuditRecorder>();
        services.TryAddSingleton<IAuditCatalog, AuditCatalog>();
        services.TryAddSingleton<AuditLogReader>();
        services.TryAddScoped<IAuditLog, PostgresAuditLog>();

        // Validated when first read, not on start: only one host is given it.
        services.AddOptions<AuditorOptions>().Bind(configuration.GetSection(AuditorOptions.Section));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<AuditorOptions>, AuditorOptionsValidator>()
        );
        services.TryAddSingleton<AuditorConnections>();
        services.TryAddSingleton<IAuditorLog, PostgresAuditorLog>();
        services.TryAddSingleton<IAuditPeriods, PostgresAuditPeriods>();
        services.TryAddSingleton<AuditReencryptor>();
        services.AddOptions<AuditSealOptions>().Bind(configuration.GetSection(AuditSealOptions.Section));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<AuditSealOptions>, AuditSealOptionsValidator>()
        );
        services.TryAddSingleton<AuditSigner>();
        services.TryAddSingleton<IAuditSeals, PostgresAuditSeals>();
        services.AddPlatformJob<TellRepetitionsJob>();
    }

    private static void AddJobs(this IServiceCollection services)
    {
        services.AddFrappeJobs();
        services.TryAddSingleton<IJobLock, PostgresJobLock>();
        services.TryAddSingleton<ExpiredRows>();
        services.TryAddSingleton<LostMessages>();
        services.AddPlatformJob<ResendLostMessagesJob>();
        services.AddPlatformJob<PurgeOutboxJob>();
        services.AddPlatformJob<PurgeInboxJob>();
        services.AddPlatformJob<PurgeWebhookInboxJob>();
        services.AddPlatformJob<PurgeIdempotencyKeysJob>();
        services.TryAddSingleton<PersonalColumnCatalog>();
        services.TryAddSingleton<PersonalDataReencryptor>();
        services.TryAddSingleton<KeyRingReencryptor>();
        services.AddPlatformJob<ReencryptPersonalDataJob>();
        services.TryAddSingleton<TenantParts>();
        services.TryAddScoped<ITenantErasures, PostgresTenantErasures>();
        services.AddPlatformJob<EmptyErasedTenantsJob>();
    }

    private static NpgsqlDataSource Connections(IServiceProvider provider)
    {
        var settings = provider.GetRequiredService<IOptions<PersistenceOptions>>().Value;
        return NpgsqlDataSource.Create(
            new NpgsqlConnectionStringBuilder(settings.ConnectionString) { MaxPoolSize = settings.MaxConnections }
        );
    }
}
