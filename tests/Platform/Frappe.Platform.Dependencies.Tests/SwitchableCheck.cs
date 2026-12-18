using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Frappe.Platform.Dependencies.Tests;

/// <summary>A dependency the test turns off and on, makes throw, or makes hang until nobody waits for it.</summary>
internal sealed class SwitchableCheck : IHealthCheck
{
    public bool Up { get; set; } = true;

    public bool Throws { get; set; }

    public bool Hangs { get; set; }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        if (Throws)
            throw new TimeoutException("Host=secret-host;Password=secret did not answer.");

        if (Hangs)
        {
            // Never answers: it ends when whoever waits for it stops waiting.
            var never = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await never.Task.WaitAsync(cancellationToken);
        }

        return Up ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("Host=secret-host is down.");
    }
}
