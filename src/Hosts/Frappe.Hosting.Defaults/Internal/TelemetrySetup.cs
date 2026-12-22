using System.Reflection;
using Frappe.Platform.Dependencies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>
/// Traces, metrics and logs through OpenTelemetry, exported over OTLP. The backend is a deployment decision:
/// the standard <c>OTEL_EXPORTER_OTLP_*</c> variables choose it, and without an endpoint nothing is exported.
/// </summary>
internal static class TelemetrySetup
{
    /// <summary>The platform's and every module's own sources and meters: <c>Frappe.Orders</c>, <c>Frappe.Platform.Triggers</c>.</summary>
    public const string OwnSources = "Frappe.*";

    public const string EndpointVariable = "OTEL_EXPORTER_OTLP_ENDPOINT";

    private const string Nats = "NATS.Net";

    private const string Cache = "ZiggyCreatures.Caching.Fusion";

    private static readonly string[] Meters =
    [
        OwnSources,
        Nats,
        Cache,
        $"{Cache}.Memory",
        $"{Cache}.Distributed",
        "System.Runtime",
        "System.Net.Http",
        "Microsoft.AspNetCore.Hosting",
        "Microsoft.AspNetCore.Server.Kestrel",
        "Microsoft.AspNetCore.RateLimiting",
        "Microsoft.AspNetCore.Diagnostics",
    ];

    /// <summary>The release this host was built from, so a regression on a dashboard leads to the version that brought it.</summary>
    private static string Release { get; } =
        typeof(TelemetrySetup)
            .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion;

    public static void AddFrappeTelemetry(this IHostApplicationBuilder builder, HostRole role)
    {
        var telemetry = builder
            .Services.AddOpenTelemetry()
            .ConfigureResource(resource =>
                resource.AddService(
                    new HostIdentity(role).ServiceName,
                    serviceNamespace: "frappe",
                    serviceVersion: Release
                )
            )
            .WithTracing(tracing =>
                tracing
                    .SetSampler(new ParentBasedSampler(new TriggerRootSampler()))
                    .AddSource(OwnSources)
                    .AddSource(Nats)
                    // What left the process; a value found in memory is not worth a span.
                    .AddSource($"{Cache}.Distributed")
                    .AddNpgsql()
                    // A call is named by the template of its path when its gateway gave it one: the path itself may
                    // carry what nobody should find in a trace.
                    .AddHttpClientInstrumentation(http =>
                        http.EnrichWithHttpRequestMessage = (activity, request) =>
                        {
                            if (GatewayRequests.PathTemplate(request) is not { } template)
                                return;

                            activity.SetTag("url.full", GatewayRequests.RecordedAddress(request));
                            activity.SetTag("url.template", template);
                        }
                    )
                    // A probe every few seconds is noise, not a request.
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        options.Filter = context =>
                            !context.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal);

                        // What a browser says of itself tells a person from another: where the platform keeps it, it is
                        // encrypted.
                        options.EnrichWithHttpRequest = (activity, _) => activity.SetTag("user_agent.original", null);
                    })
            )
            .WithMetrics(metrics => metrics.AddMeter(Meters).AddNpgsqlInstrumentation());

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        if (!string.IsNullOrWhiteSpace(builder.Configuration[EndpointVariable]))
            telemetry.UseOtlpExporter();
    }
}
