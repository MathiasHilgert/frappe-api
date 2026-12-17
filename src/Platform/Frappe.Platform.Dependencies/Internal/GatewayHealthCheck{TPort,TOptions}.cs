using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Dependencies.Internal;

/// <summary>Asks the provider for its health path, through the gateway's own client.</summary>
/// <typeparam name="TPort">The gateway's port, which names its client.</typeparam>
/// <typeparam name="TOptions">The gateway's options.</typeparam>
internal sealed class GatewayHealthCheck<TPort, TOptions>(IHttpClientFactory clients, IOptions<TOptions> options)
    : IHealthCheck
    where TOptions : GatewayOptions
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        using var client = clients.CreateClient(typeof(TPort).Name);
        using var response = await client.GetAsync(
            new Uri(options.Value.HealthPath, UriKind.Relative),
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );
        return response.StatusCode < HttpStatusCode.InternalServerError
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy();
    }
}
