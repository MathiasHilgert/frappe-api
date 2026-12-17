using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Platform.Notifications.Internal;

/// <summary>The provider's API answers. What it says does not matter: this asks nothing of the account.</summary>
internal sealed class EmailHealthCheck(IHttpClientFactory clients) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        using var client = clients.CreateClient(NotificationsServiceCollectionExtensions.EmailClient);
        using var response = await client.GetAsync(
            new Uri("./", UriKind.Relative),
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken
        );
        return response.StatusCode < HttpStatusCode.InternalServerError
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy();
    }
}
