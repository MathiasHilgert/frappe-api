using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using DotNet.Testcontainers.Builders;
using Frappe.Hosting.Defaults;
using Frappe.Hosting.Defaults.Internal.Tenancy;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Blobs;
using Frappe.Platform.Caching;
using Frappe.Platform.Domain;
using Frappe.Platform.FeatureFlags;
using Frappe.Platform.Messaging.Nats;
using Frappe.Platform.Messaging.Nats.Internal;
using Frappe.Platform.Modules;
using Frappe.Platform.Notifications;
using Frappe.Platform.Persistence;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Persistence.Internal.Webhooks;
using Frappe.Platform.Persistence.Migrations;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Testcontainers.Nats;
using Testcontainers.PostgreSql;

namespace Frappe.Platform.Testing;

/// <summary>
/// The platform's integration fixture: real PostgreSQL, started once per test session and migrated once by the
/// real migrator. Tests connect as the runtime role, so row-level security applies exactly as in production,
/// and each test works in its own tenant, so tests run in parallel and never clean the database.
/// </summary>
public abstract class FrappeApp(IEnumerable<IModule> modules) : IAsyncDisposable
{
    public const string RuntimeRole = "frappe_runtime";

    /// <summary>The role that reads, seals and cleans the audit.</summary>
    public const string AuditorRole = "frappe_auditor";

    private const string RuntimePassword = "runtime";

    private const string AuditorPassword = "auditor";

    private readonly IReadOnlyList<IModule> _modules = [.. modules];
    private readonly ServiceCollection _services = new();
    private readonly RuntimeFaults _faults = new();
    private readonly InMemoryTenantDirectory _tenants = new();
    private readonly InMemoryTenantLocales _locales = new();
    private readonly BackingServices _backing = new();
    private PostgreSqlContainer? _postgres;
    private NatsContainer? _nats;
    private MessageBroker? _broker;
    private NatsCredentials? _natsCredentials;
    private string? _authorityFile;
    private ServiceProvider? _provider;
    private Dictionary<string, string?>? _settings;
    private WebApplication? _api;

    /// <summary>The connection string of the owner role. Tests use it only to inspect or sabotage the database.</summary>
    public string OwnerConnectionString => Postgres.GetConnectionString();

    /// <summary>The connection string of the runtime role, which every host and every test uses.</summary>
    public string RuntimeConnectionString =>
        new NpgsqlConnectionStringBuilder(OwnerConnectionString)
        {
            Username = RuntimeRole,
            Password = RuntimePassword,
        }.ConnectionString;

    /// <summary>The connection string of the role that reads, seals and cleans the audit.</summary>
    public string AuditorConnectionString =>
        new NpgsqlConnectionStringBuilder(OwnerConnectionString)
        {
            Username = AuditorRole,
            Password = AuditorPassword,
        }.ConnectionString;

    /// <summary>The configuration every host of this session needs to reach the same PostgreSQL and NATS.</summary>
    public IReadOnlyDictionary<string, string?> Settings => _settings ?? throw NotStarted();

    public IServiceProvider Services => _provider ?? throw NotStarted();

    /// <summary>Crashes the messaging runtime at an exact point, for one tenant's messages.</summary>
    public MessagingFaults Faults => new(_faults);

    /// <summary>The messages on the wire: publish one by hand, or read a module's dead letters.</summary>
    public MessageBroker Broker =>
        _broker ??= new MessageBroker(
            (_nats ?? throw NotStarted()).GetConnectionString(),
            _natsCredentials!,
            _authorityFile!
        );

    /// <summary>The emails that were delivered.</summary>
    public Mailbox Mailbox => _backing.Mailbox;

    internal ITriggerPipeline Pipeline => Services.GetRequiredService<ITriggerPipeline>();

    /// <summary>
    /// Whether this fixture runs the relay, the consumers and the dead-letter forwarder itself. A fixture that
    /// starts the real Worker host turns it off, so that the host is the only one doing that work.
    /// </summary>
    protected virtual bool RunsMessaging => true;

    /// <summary>Where another container finds PostgreSQL.</summary>
    protected string PostgresAddress => Postgres.IpAddress;

    private PostgreSqlContainer Postgres => _postgres ?? throw NotStarted();

    /// <summary>Polls until <paramref name="condition"/> holds. Asynchronous work has no moment to wait for, only a deadline.</summary>
    public static async Task WaitUntilAsync(Func<Task<bool>> condition, string what, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(condition);
        var deadline = TimeProvider.System.GetTimestamp();
        while (!await condition())
        {
            if (TimeProvider.System.GetElapsedTime(deadline) > (timeout ?? TimeSpan.FromSeconds(20)))
                throw new TimeoutException($"Timed out waiting until {what}.");

#pragma warning disable RS0030 // This is the polling helper that every other test uses instead of a delay.
            await Task.Delay(TimeSpan.FromMilliseconds(25));
#pragma warning restore RS0030
        }
    }

    /// <summary>A new active tenant, unknown to every other test and known to the platform's directory.</summary>
    public Task<TenantId> NewTenantAsync(bool active = true, string? locale = null)
    {
        var tenant = new TenantId(Guid.CreateVersion7());
        _tenants.Register(tenant, active);
        if (locale is not null)
            _locales.Set(tenant, Locale.Create(locale).Value);

        return Task.FromResult(tenant);
    }

    /// <summary>Turns a feature on or off for a tenant. A replica that already read the tenant's flags sees it later.</summary>
    public Task SetFeatureAsync(TenantId tenant, string name, bool enabled = true) =>
        ExecuteAsOwnerAsync(
            $"""
            SET app.tenant_id = '{tenant}';
            INSERT INTO platform.feature_flags (tenant_id, name, enabled) VALUES ('{tenant}', '{name}', {enabled})
            ON CONFLICT (tenant_id, name) DO UPDATE SET enabled = excluded.enabled, updated_at = now()
            """
        );

    /// <summary>Freezes NATS: it keeps its connections and answers nothing, until <see cref="ThawBrokerAsync"/>.</summary>
    public Task FreezeBrokerAsync() => (_nats ?? throw NotStarted()).PauseAsync();

    public Task ThawBrokerAsync() => (_nats ?? throw NotStarted()).UnpauseAsync();

    /// <summary>
    /// Freezes PostgreSQL: it keeps its connections, takes new ones and answers nothing, for good. Only a
    /// fixture that nobody else shares may.
    /// </summary>
    public Task FreezeDatabaseAsync() => Postgres.PauseAsync();

    public async Task StartAsync()
    {
        ModuleCommands.Watch(_modules.Select(module => module.Name));
        _postgres = CreatePostgres();
        _nats = await CreateNatsAsync();
        await Task.WhenAll(_postgres.StartAsync(), _nats.StartAsync(), _backing.StartAsync());

        await ExecuteAsOwnerAsync(
            $"""
            CREATE ROLE {RuntimeRole} LOGIN PASSWORD '{RuntimePassword}' NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
            CREATE ROLE {AuditorRole} LOGIN PASSWORD '{AuditorPassword}' NOSUPERUSER NOBYPASSRLS NOCREATEDB NOCREATEROLE;
            """
        );
        await MigrateAsync(RuntimeRole);

        _settings = ConnectionSettings();
        _backing.AddTo(_settings);
        ConfigureSettings(_settings);
        await PrepareAsync(_settings);
        var configuration = Configuration(_settings);
        _services.AddSingleton<IConfiguration>(configuration);

        // Set FRAPPE_TEST_LOGS=1 to see what the runtime logs while a test runs.
        if (Environment.GetEnvironmentVariable("FRAPPE_TEST_LOGS") is "1")
            _services.AddLogging(logging => logging.AddSimpleConsole().SetMinimumLevel(LogLevel.Information));

        _services.AddFrappeTriggers();
        _services.AddFrappePersistence(configuration);
        _services.AddFrappeCaching(configuration);
        _services.AddFrappeFeatureFlags();
        _services.AddFrappeBlobs(configuration);
        if (RunsMessaging)
        {
            _services.AddFrappeMessagingRuntime(configuration);
            _services.AddFrappeNotifications(configuration);
            _services.Configure<MessagingOptions>(ConfigureMessaging);
            _services.AddSingleton<IRuntimeFaults>(_faults);
        }

        _services.AddModules(configuration, _modules);
        _services.Replace(ServiceDescriptor.Singleton<IAuthorizer, TestAuthorizer>());
        _services.AddSingleton<ITenantDirectory>(_tenants);
        _services.AddSingleton<ITenantLocales>(_locales);
        Configure(_services);
        _provider = _services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }
        );

        // The relay, the consumers and the dead-letter forwarder run in-process, as they do in the Worker.
        // Streams and consumers exist before the first test publishes by hand.
        if (RunsMessaging)
            await _provider.GetRequiredService<Topology>().EnsureAsync(CancellationToken.None);

        foreach (var hosted in _provider.GetServices<IHostedService>())
            await hosted.StartAsync(CancellationToken.None);

        _api = await StartApiAsync(_settings);
    }

    /// <summary>Gives a real host this fixture's fault points, so <see cref="Faults"/> reaches into it.</summary>
    public void AddFaultsTo(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Replace(ServiceDescriptor.Singleton<IRuntimeFaults>(_faults));
    }

    /// <summary>Runs the real migrator as the owner role, the way the Migrator host does.</summary>
    public async Task MigrateAsync(string runtimeRole, Action<IServiceCollection>? configure = null)
    {
        var configuration = Configuration(
            new(StringComparer.Ordinal)
            {
                [$"{MigratorOptions.Section}:ConnectionString"] = OwnerConnectionString,
                [$"{MigratorOptions.Section}:RuntimeRole"] = runtimeRole,
            }
        );
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddFrappeMigrator(configuration);
        services.AddModules(configuration, _modules);
        configure?.Invoke(services);
        await using var provider = services.BuildServiceProvider();
        await provider.GetRequiredService<ISchemaMigrator>().MigrateAsync(CancellationToken.None);
    }

    /// <summary>An authenticated caller of one tenant with exactly these permissions, as an endpoint sees it.</summary>
    public FrappeClient ClientFor(TenantId tenant, params string[] permissions) =>
        new(
            this,
            new TestPrincipal(PrincipalKind.User, "user-1", tenant, permissions.ToHashSet(StringComparer.Ordinal)),
            TriggerKind.Endpoint
        );

    /// <summary>
    /// An HTTP client of the Api host for a member of <paramref name="tenant"/> with exactly these permissions.
    /// Its base address is the tenant's route group: <c>/v1/businesses/{tenant}/</c>.
    /// </summary>
    public HttpClient HttpFor(TenantId tenant, params string[] permissions) =>
        Http(new TestSession { Memberships = [tenant], Permissions = permissions }, tenant);

    /// <summary>An HTTP client of the Api host for any session, or for none.</summary>
    [SuppressMessage(
        "ApiDesign",
        "RS0030:Do not use banned APIs",
        Justification = "It calls a server in memory: there is no network to be resilient to."
    )]
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The client owns its handler and disposes it."
    )]
    public HttpClient Http(TestSession? session = null, TenantId? tenant = null)
    {
        var server = (_api ?? throw NotStarted()).GetTestServer();
        HttpClient client = new(new TracedRequests(server.CreateHandler()))
        {
            BaseAddress = tenant is { } scoped
                ? new Uri($"http://localhost/v1/businesses/{scoped}/")
                : new Uri("http://localhost/"),
        };
        if (session is not null)
        {
            client.DefaultRequestHeaders.Authorization = new(
                TestAuthenticator.SchemeName,
                TestAuthenticator.Encode(session)
            );
        }

        return client;
    }

    /// <summary>An authenticated caller in no tenant, as the endpoint of a global route sees it.</summary>
    public FrappeClient UserInNoTenant(params string[] permissions) =>
        new(
            this,
            new TestPrincipal(
                PrincipalKind.User,
                "user-1",
                TenantId: null,
                permissions.ToHashSet(StringComparer.Ordinal)
            ),
            TriggerKind.Endpoint
        );

    /// <summary>The platform itself working in one tenant, as a subscriber or a job runs: never over HTTP.</summary>
    public FrappeClient SystemFor(TenantId tenant) =>
        new(
            this,
            new TestPrincipal(
                PrincipalKind.System,
                SubjectId: null,
                tenant,
                new HashSet<string>(StringComparer.Ordinal)
            ),
            TriggerKind.Subscriber
        );

    /// <summary>The platform itself working in no tenant, as a global job or the subscriber of a global event runs.</summary>
    public FrappeClient SystemInNoTenant() =>
        new(
            this,
            new TestPrincipal(
                PrincipalKind.System,
                SubjectId: null,
                TenantId: null,
                new HashSet<string>(StringComparer.Ordinal)
            ),
            TriggerKind.Job
        );

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "A test fixture: the SQL is written by the test itself."
    )]
    public async Task ExecuteAsOwnerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Decrypts the payload a webhook inbox still holds; <see langword="null"/> when there is none. Production code
    /// reads a payload only to translate it.
    /// </summary>
    public async Task<byte[]?> ReadWebhookAsync(string module, string provider, string notificationId)
    {
        var row = $"FROM {module}.webhook_inbox WHERE provider = '{provider}' AND notification_id = '{notificationId}'";
        var payload = await ScalarAsOwnerAsync<byte[]>($"SELECT payload {row}");
        var keyId = await ScalarAsOwnerAsync<string>($"SELECT key_id {row}");
        return payload is null
            ? null
            : Services
                .GetRequiredService<WebhookPayloadProtector>()
                .Unprotect(new WebhookNotification(module, provider, notificationId), keyId!, payload);
    }

    /// <summary>
    /// Protects a personal value of one row with a configured key that is no longer the current one, as it was
    /// stored before a rotation.
    /// </summary>
    public string ProtectWithKey(string keyId, TenantId? tenant, string table, string column, Guid row, string value)
    {
        var current = Services.GetRequiredService<IOptions<PersonalDataOptions>>().Value;
        PersonalDataOptions older = new() { CurrentKeyId = keyId, LookupKey = current.LookupKey };
        foreach (var (id, key) in current.Keys)
            older.Keys[id] = key;

        return new PersonalDataProtector(Options.Create(older)).Protect(
            tenant?.Value ?? PersonalDataProtector.NoTenant,
            new PersonalLocation(table, column, row.ToString("D")),
            value
        );
    }

    /// <summary>
    /// Where an entry of the audit says it was done from: the address and the device, decrypted; <c>none</c> for what it
    /// does not have.
    /// </summary>
    public async Task<string> OriginOfAsync(Guid entry, TenantId? tenant)
    {
        List<string> parts = [];
        foreach (var part in (string[])["address", "device"])
        {
            var stored = await ScalarAsAuditorAsync<string>(
                $"SELECT value FROM platform.audit_origins WHERE entry_id = '{entry}' AND part = '{part}'"
            );
            parts.Add(
                stored is null
                    ? "none"
                    : Services
                        .GetRequiredService<PersonalDataProtector>()
                        .Unprotect(
                            tenant?.Value ?? PersonalDataProtector.NoTenant,
                            new PersonalLocation("platform.audit_origins", part, entry.ToString("D")),
                            stored
                        )
            );
        }

        return string.Join('|', parts);
    }

    /// <summary>Reads one value as the owner role, which sees every tenant's rows.</summary>
    public Task<T?> ScalarAsOwnerAsync<T>(string sql) => ScalarAsync<T>(OwnerConnectionString, tenant: null, sql);

    /// <summary>
    /// Reads one value with raw SQL as the runtime role, in a transaction of the given tenant or of no tenant:
    /// what a handler that bypassed EF Core entirely would see.
    /// </summary>
    public Task<T?> ScalarAsRuntimeAsync<T>(TenantId? tenant, string sql) =>
        ScalarAsync<T>(RuntimeConnectionString, tenant, sql);

    /// <summary>Runs SQL as the auditor, which works in no tenant.</summary>
    public Task<T?> ScalarAsAuditorAsync<T>(string sql) => ScalarAsync<T>(AuditorConnectionString, tenant: null, sql);

    public async ValueTask DisposeAsync()
    {
        if (_provider is not null)
        {
            foreach (var hosted in _provider.GetServices<IHostedService>())
                await hosted.StopAsync(CancellationToken.None);

            await _provider.DisposeAsync();
        }

        if (_api is not null)
            await _api.DisposeAsync();

        if (_broker is not null)
            await _broker.DisposeAsync();

        if (_nats is not null)
            await _nats.DisposeAsync();

        await _backing.DisposeAsync();

        if (_authorityFile is not null)
            File.Delete(_authorityFile);

        if (_postgres is not null)
            await _postgres.DisposeAsync();

        GC.SuppressFinalize(this);
    }

    internal Type ImplementationOf(Type service) =>
        _services.LastOrDefault(descriptor => descriptor.ServiceType == service)?.ImplementationType
        ?? throw new InvalidOperationException($"No handler is registered for {service.Name}.");

    /// <summary>Adds the settings the fixture's modules need, before anything reads them.</summary>
    protected virtual void ConfigureSettings(IDictionary<string, string?> settings) { }

    /// <summary>Starts what stands between the runtime and its containers, such as a connection pooler.</summary>
    protected virtual Task PrepareAsync(IDictionary<string, string?> settings) => Task.CompletedTask;

    /// <summary>Changes the services of the fixture's runtime and of its Api host alike, for example the clock.</summary>
    protected virtual void Configure(IServiceCollection services) { }

    /// <summary>Changes the services of the Api host only.</summary>
    protected virtual void ConfigureApi(IServiceCollection services) { }

    /// <summary>The production schedule takes minutes; tests keep its shape (five retries) in milliseconds.</summary>
    protected virtual void ConfigureMessaging(MessagingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.RetrySchedule = [.. Enumerable.Repeat(TimeSpan.FromMilliseconds(50), 5)];
        options.AckWait = TimeSpan.FromSeconds(2);
        options.PollInterval = TimeSpan.FromMilliseconds(100);
        options.BacklogInterval = TimeSpan.FromMilliseconds(200);
        options.ShutdownGrace = TimeSpan.FromSeconds(2);
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "A test fixture: the SQL is written by the test itself."
    )]
    private static async Task<T?> ScalarAsync<T>(string connectionString, TenantId? tenant, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        if (tenant is { } current)
        {
            await using var setTenant = new NpgsqlCommand(
                "SELECT set_config('app.tenant_id', $1, true)",
                connection,
                transaction
            );
            setTenant.Parameters.Add(new NpgsqlParameter { Value = current.Value.ToString("D") });
            await setTenant.ExecuteNonQueryAsync();
        }

        await using var command = new NpgsqlCommand(sql, connection, transaction);
        var value = await command.ExecuteScalarAsync();
        await transaction.CommitAsync();
        return value is null or DBNull ? default : (T)value;
    }

    /// <summary>
    /// The data directory lives in memory and durability is off: the database is thrown away with the session. The
    /// fixture's runtime, its Api host and the tests themselves hold four pools of up to 100 connections, and every
    /// test runs at once.
    /// </summary>
    private static PostgreSqlContainer CreatePostgres() =>
        new PostgreSqlBuilder("postgres:18.7")
            .WithTmpfsMount("/var/lib/postgresql")
            .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off")
            .WithCommand("-c", "max_connections=500")
            .Build();

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static IConfigurationRoot Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static string RandomKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static InvalidOperationException NotStarted() => new("The app has not been started.");

    /// <summary>
    /// The Api host, composed the way its own Program composes it, plus the fixture's modules, authenticator and
    /// authorizer. The relay and the consumers stay in the fixture's own services, as they do in the Worker.
    /// </summary>
    private async Task<WebApplication> StartApiAsync(Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Development }
        );
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(settings);

        // One test never throttles another: the limits have their own tests.
        builder.Configuration["Api:DefaultRateLimit:PermitLimit"] = "1000000";
        builder.WebHost.UseTestServer();
        builder.AddFrappeDefaults(HostRole.Api);
        builder.AddModules(_modules);
        builder.Services.AddSingleton<IStartupFilter, ConnectsFrom>();
        builder.Services.AddSingleton<IAuthenticator, TestAuthenticator>();
        builder.Services.AddSingleton<IAuthorizer, TestAuthorizer>();
        builder.Services.AddSingleton<ITenantDirectory>(_tenants);
        builder.Services.AddSingleton<ITenantLocales>(_locales);
        Configure(builder.Services);
        ConfigureApi(builder.Services);

        var app = builder.Build();
        try
        {
            app.MapFrappe();
            await app.StartAsync();
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }

        return app;
    }

    /// <summary>Where the session's containers are, as the hosts read it from their configuration.</summary>
    private Dictionary<string, string?> ConnectionSettings() =>
        new(StringComparer.Ordinal)
        {
            [$"{PersistenceOptions.Section}:ConnectionString"] = RuntimeConnectionString,
            [$"{PersonalDataOptions.Section}:Keys:k1"] = RandomKey(),
            [$"{PersonalDataOptions.Section}:CurrentKeyId"] = "k1",
            [$"{PersonalDataOptions.Section}:LookupKey"] = RandomKey(),
            [$"{WebhookOptions.Section}:Keys:k1"] = RandomKey(),
            [$"{WebhookOptions.Section}:CurrentKeyId"] = "k1",
            ["ConnectionStrings:Relay"] = RuntimeConnectionString,
            [$"{AuditorOptions.Section}:ConnectionString"] = AuditorConnectionString,
            [$"{AuditSealOptions.Section}:SigningKey"] = RandomKey(),
            [$"{AuditSealOptions.Section}:Bucket"] = "frappe",
            [$"{LocalizationOptions.Section}:Supported:0"] = "es",
            [$"{LocalizationOptions.Section}:Supported:1"] = "es-AR",
            [$"{LocalizationOptions.Section}:Supported:2"] = "es-MX",
            [$"{LocalizationOptions.Section}:Content:0"] = "en",
            [$"{LocalizationOptions.Section}:Content:1"] = "es",
            [$"{LocalizationOptions.Section}:Content:2"] = "fr",
            [$"{LocalizationOptions.Section}:Content:3"] = "pt",
            [$"{LocalizationOptions.Section}:Content:4"] = "pt-BR",
            ["Scheduler:ConnectionString"] = RuntimeConnectionString,
            [$"{NatsOptions.Section}:Servers"] = _nats!.GetConnectionString(),
            [$"{NatsOptions.Section}:Seed"] = _natsCredentials!.Seed,
            [$"{NatsOptions.Section}:CaFile"] = _authorityFile,
        };

    /// <summary>NATS runs as in production: TLS for every client and one NKey, both generated for this session.</summary>
    private async Task<NatsContainer> CreateNatsAsync()
    {
        _natsCredentials = NatsCredentials.Generate();
        _authorityFile = Path.Combine(Path.GetTempPath(), $"frappe-test-ca-{Guid.NewGuid():N}.pem");
        await File.WriteAllTextAsync(_authorityFile, _natsCredentials.Authority);
        return new NatsBuilder("nats:2.15.3")
            .WithResourceMapping(
                Bytes(_natsCredentials.ServerConfiguration),
                FilePath.Of(NatsCredentials.ConfigurationPath)
            )
            .WithResourceMapping(Bytes(_natsCredentials.Certificate), FilePath.Of(NatsCredentials.CertificatePath))
            .WithResourceMapping(Bytes(_natsCredentials.PrivateKey), FilePath.Of(NatsCredentials.PrivateKeyPath))
            .WithCommand("--config", NatsCredentials.ConfigurationPath)
            .Build();
    }
}
