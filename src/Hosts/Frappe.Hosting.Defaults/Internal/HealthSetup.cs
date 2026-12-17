using System.Text.Json;
using Frappe.Platform.Dependencies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>
/// Liveness and readiness on every runtime host. They are answered before anything else in the request pipeline
/// (HTTPS redirection, rate limits, authentication), because an orchestrator's probe is none of those callers.
/// </summary>
internal static class HealthSetup
{
    private static readonly TimeSpan RefreshPeriod = TimeSpan.FromSeconds(10);

    public static void AddFrappeHealth(this IServiceCollection services)
    {
        services.AddHealthChecks();
        services.AddSingleton<IStartupFilter, HealthStartupFilter>();

        // Dependencies are checked on a clock as well as on every probe, so the pipeline's required-dependencies
        // step knows a dependency is down even when nothing is probing this host.
        services.AddSingleton<IHealthCheckPublisher, NoPublisher>();
        services.Configure<HealthCheckPublisherOptions>(options =>
        {
            options.Delay = TimeSpan.FromSeconds(1);
            options.Period = RefreshPeriod;
            options.Predicate = IsDependency;
        });
    }

    private static bool IsDependency(HealthCheckRegistration check) =>
        check.Tags.Contains(DependencyServiceCollectionExtensions.ReadinessTag);

    private static Task WriteAsync(HttpContext context, HealthReport report)
    {
        // Names and states only: no address, no error message, no duration.
        var body = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["status"] = report.Status.ToString(),
            ["dependencies"] = report.Entries.ToDictionary(
                entry => entry.Key,
                entry => entry.Value.Description ?? entry.Value.Status.ToString(),
                StringComparer.Ordinal
            ),
        };
        context.Response.ContentType = "application/json";
        return JsonSerializer.SerializeAsync(context.Response.Body, body, cancellationToken: context.RequestAborted);
    }

    private sealed class HealthStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                app.UseHealthChecks(HealthPaths.Live, new HealthCheckOptions { Predicate = _ => false });
                app.UseHealthChecks(
                    HealthPaths.Ready,
                    new HealthCheckOptions
                    {
                        Predicate = IsDependency,
                        ResponseWriter = WriteAsync,
                        ResultStatusCodes =
                        {
                            [HealthStatus.Healthy] = StatusCodes.Status200OK,
                            [HealthStatus.Degraded] = StatusCodes.Status200OK,
                            [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
                        },
                    }
                );
                next(app);
            };
    }

    private sealed class NoPublisher : IHealthCheckPublisher
    {
        public Task PublishAsync(HealthReport report, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
