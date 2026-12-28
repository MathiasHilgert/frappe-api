using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Frappe.Api;
using Frappe.Hosting.Defaults;
using Frappe.Jobs;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging;
using Frappe.Platform.Messaging.Nats;
using Frappe.Platform.Testing;
using Frappe.Widgets.Contracts.Events;
using Frappe.Worker;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>Every host loads every module; each host does only the work of its role.</summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class HostRoleTests(HostsApp app)
{
    private static readonly string[] ClockWork = ["ScheduleSynchronizer", "StoppableClock"];

    private static readonly string[] MessagingWork =
    [
        "OutboxRelay",
        "WebhookRelay",
        "SubscriberHost",
        "DeadLetterForwarder",
        "BacklogMonitor",
    ];

    [Test]
    public async Task Api_IsReady_AndStartsNoMessagingWork()
    {
        await using var host = new HostFactory<ApiHost>(app);
        using var client = host.CreateClient();

        var ready = await ReadyAsync(client);

        await Assert.That(ready.Status).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(ready.Dependencies)
            .IsEquivalentTo([
                "calibration-gateway",
                "georef-addresses",
                "google-addresses",
                "leaked-passwords",
                "official-holidays",
                "picture-preparer",
                "picture-store",
                "postgresql",
                "translation-provider",
                "valkey",
            ]);
        await Assert.That(Hosted(host.Services).Intersect(MessagingWork, StringComparer.Ordinal)).IsEmpty();
        await Assert.That(Hosted(host.Services).Intersect(ClockWork, StringComparer.Ordinal)).IsEmpty();
    }

    [Test]
    [NotInParallel(HostsApp.WorkerKey)]
    public async Task Worker_IsReady_RunsTheMessagingWork_AndMapsNoEndpoint()
    {
        await using var host = new HostFactory<WorkerHost>(app);
        using var client = host.CreateClient();

        var ready = await ReadyAsync(client);

        await Assert.That(ready.Status).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(ready.Dependencies.Order(StringComparer.Ordinal))
            .IsEquivalentTo([
                "calibration-gateway",
                "email",
                "nats",
                "georef-addresses",
                "google-addresses",
                "leaked-passwords",
                "official-holidays",
                "picture-preparer",
                "picture-store",
                "postgresql",
                "translation-provider",
                "valkey",
            ]);
        await Assert
            .That(Hosted(host.Services).Intersect(MessagingWork, StringComparer.Ordinal).Count())
            .IsEqualTo(MessagingWork.Length);
        await Assert.That(Hosted(host.Services).Intersect(ClockWork, StringComparer.Ordinal)).IsEmpty();
        await Assert.That(host.Services.GetRequiredService<EndpointDataSource>().Endpoints).IsEmpty();
    }

    [Test]
    public async Task Jobs_IsReady_RunsOnlyTheClock_AndMapsNoEndpoint()
    {
        await using var host = new HostFactory<JobsHost>(app);
        using var client = host.CreateClient();

        var ready = await ReadyAsync(client);

        await Assert.That(ready.Status).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(ready.Dependencies).Contains("seal-store");
        await Assert.That(Hosted(host.Services).Intersect(MessagingWork, StringComparer.Ordinal)).IsEmpty();
        await Assert
            .That(Hosted(host.Services).Intersect(ClockWork, StringComparer.Ordinal).Count())
            .IsEqualTo(ClockWork.Length);
        await Assert.That(host.Services.GetRequiredService<EndpointDataSource>().Endpoints).IsEmpty();
    }

    [Test]
    [NotInParallel(HostsApp.WorkerKey)]
    public async Task Worker_ConsumesAMessage_InTheTraceOfWhateverSentIt()
    {
        List<Activity> consumed = [];
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name.StartsWith("Frappe.", StringComparison.Ordinal),
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (consumed)
                    consumed.Add(activity);
            },
        };
        ActivitySource.AddActivityListener(listener);
        await using var host = new HostFactory<WorkerHost>(app);
        using var client = host.CreateClient();
        await FrappeApp.WaitUntilAsync(() => app.Broker.HasStreamAsync("widgets"), "the Worker declares the stream");
        var tenant = await app.NewTenantAsync();
        var widget = Guid.CreateVersion7();
        var sender = ActivityContext.Parse("00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01", traceState: null);

        await app.Broker.PublishAsync(
            new WidgetAssembledV1(widget, "Traced", 1, TimeProvider.System.GetUtcNow()),
            new MessageEnvelope
            {
                Id = Guid.CreateVersion7().ToString("D"),
                Source = "frappe.widgets",
                Type = "frappe.widgets.widget.assembled.v1",
                Time = TimeProvider.System.GetUtcNow(),
                TenantId = tenant,
                CorrelationId = Guid.CreateVersion7().ToString("N"),
                TraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01",
            }
        );

        await FrappeApp.WaitUntilAsync(
            async () =>
                await app.ScalarAsRuntimeAsync<long>(
                    tenant,
                    $"SELECT count(*) FROM widgets.ledger_entries WHERE widget_id = '{widget:D}'"
                ) == 1,
            "the Worker records the assembled widget"
        );

        // The span ends after the commit that made the row visible, so it is waited for, not assumed.
        Activity[] spans = [];
        await FrappeApp.WaitUntilAsync(
            () =>
            {
                lock (consumed)
                    spans = [.. consumed.Where(activity => activity.TraceId == sender.TraceId)];

                return Task.FromResult(spans.Any(activity => activity.Kind == ActivityKind.Consumer));
            },
            "the Worker's span of the message ends"
        );

        await Assert.That(spans.Count(activity => activity.Kind == ActivityKind.Consumer)).IsEqualTo(1);
        await Assert
            .That(spans.Single(activity => activity.Kind == ActivityKind.Consumer).ParentSpanId)
            .IsEqualTo(sender.SpanId);
    }

    [Test]
    [Arguments("Persistence:ConnectionString", "ConnectionString")]
    [Arguments("PersonalData:CurrentKeyId", "CurrentKeyId")]
    [Arguments("PersonalData:LookupKey", "LookupKey")]
    [Arguments("Webhooks:CurrentKeyId", "CurrentKeyId")]
    [Arguments("Identity:CodeKey", "Identity:CodeKey")]
    [Arguments("Businesses:InvitationKey", "Businesses:InvitationKey")]
    [Arguments("Console:Address", "Console:Address")]
    public async Task Api_WithoutARequiredSetting_RefusesToStart_AndNamesIt(string key, string named)
    {
        await using var host = new HostFactory<ApiHost>(app, overrides: Without(key));

        var failure = await Assert.That(() => host.CreateClient()).Throws<OptionsValidationException>();

        await Assert.That(failure!.Message).Contains(named);
    }

    [Test]
    public async Task Worker_WithoutTheWebhookKey_RefusesToStart_AndNamesIt()
    {
        await using var host = new HostFactory<WorkerHost>(app, overrides: Without("Webhooks:CurrentKeyId"));

        var failure = await Assert.That(() => host.CreateClient()).Throws<OptionsValidationException>();

        await Assert.That(failure!.Message).Contains("CurrentKeyId");
    }

    [Test]
    public async Task Worker_WithoutNats_RefusesToStart_AndNamesIt()
    {
        await using var host = new HostFactory<WorkerHost>(app, overrides: Without("Nats:Servers"));

        var failure = await Assert.That(() => host.CreateClient()).Throws<OptionsValidationException>();

        await Assert.That(failure!.Message).Contains("Servers");
    }

    [Test]
    [Arguments("Endpoint")]
    [Arguments("Bucket")]
    [Arguments("AccessKey")]
    public async Task Jobs_ToldHalfOfWhereTheSealsGo_RefusesToStart_AndNamesTheRest(string missing)
    {
        await using var host = new HostFactory<JobsHost>(app, overrides: Without($"Audit:Seals:{missing}"));

        var failure = await Assert.That(() => host.CreateClient()).Throws<OptionsValidationException>();

        await Assert.That(failure!.Message).Contains(missing);
    }

    [Test]
    [Arguments("Development")]
    [Arguments("Production")]
    public async Task Jobs_WithNobodyWhoListsTheTenants_RefusesToStart_AndSaysWhy(string environment)
    {
        await using var host = new HostFactory<JobsHost>(app, environment, configure: services =>
            services.RemoveAll<ITenantDirectory>()
        );

        var failure = await Assert.That(() => host.CreateClient()).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(nameof(ITenantDirectory));
    }

    /// <summary>The module of the businesses answers for them in every host, and nothing stands in for it.</summary>
    [Test]
    [Arguments("Development")]
    [Arguments("Production")]
    public async Task Jobs_AsksTheModuleOfTheBusinesses_WhichTenantsThereAre(string environment)
    {
        await using var host = new HostFactory<JobsHost>(app, environment);

        var directory = host.Services.GetRequiredService<ITenantDirectory>();

        await Assert.That(directory.GetType().Assembly.GetName().Name).IsEqualTo("Frappe.Businesses.Infrastructure");
    }

    [Test]
    public async Task HostShutdown_OutlastsTheGraceGivenToMessagesInFlight()
    {
        await using var host = new HostFactory<JobsHost>(app);

        var timeout = host.Services.GetRequiredService<IOptions<HostOptions>>().Value.ShutdownTimeout;

        await Assert.That(timeout).IsEqualTo(FrappeDefaultsExtensions.ShutdownTimeout);
        await Assert.That(timeout).IsGreaterThan(new MessagingOptions().ShutdownGrace);
    }

    [Test]
    [NotInParallel(HostsApp.WorkerKey)]
    [Arguments("Concurrency", "0")]
    [Arguments("DeadLetterRetention", "29.00:00:00")]
    [Arguments("StreamRetention", "00:01:00")]
    [Arguments("Lease", "00:02:00")]
    [Arguments("DuplicateWindow", "00:30:00")]
    public async Task Worker_WithInvalidMessagingSettings_RefusesToStart_AndNamesThem(string setting, string value)
    {
        Dictionary<string, string?> invalid = new(StringComparer.Ordinal) { ["Messaging:" + setting] = value };
        await using var host = new HostFactory<WorkerHost>(app, overrides: invalid);

        var failure = await Assert.That(() => host.CreateClient()).Throws<OptionsValidationException>();

        await Assert.That(failure!.Message).Contains(setting);
        await Assert.That(failure.OptionsType).IsEqualTo(typeof(MessagingOptions));
    }

    private static Dictionary<string, string?> Without(string key) =>
        new(StringComparer.Ordinal) { [key] = string.Empty };

    private static IEnumerable<string> Hosted(IServiceProvider services) =>
        services.GetServices<IHostedService>().Select(service => service.GetType().Name);

    private static async Task<(HttpStatusCode Status, string[] Dependencies)> ReadyAsync(HttpClient client)
    {
        using var live = await client.GetAsync(new Uri(HealthPaths.Live, UriKind.Relative));
        live.EnsureSuccessStatusCode();

        using var ready = await client.GetAsync(new Uri(HealthPaths.Ready, UriKind.Relative));
        using var body = JsonDocument.Parse(await ready.Content.ReadAsStringAsync());
        return (
            ready.StatusCode,
            [.. body.RootElement.GetProperty("dependencies").EnumerateObject().Select(dependency => dependency.Name)]
        );
    }
}
