using System.Diagnostics.Metrics;

namespace Frappe.Hosting.Defaults.Internal.RateLimiting;

internal static class RateLimitTelemetry
{
    private static readonly Meter Meter = new("Frappe.Platform.RateLimit");

    private static readonly Counter<long> Fallbacks = Meter.CreateCounter<long>(
        "frappe.platform.rate_limit.fallbacks",
        description: "Requests counted by one replica alone because the shared windows did not answer. While it grows, a caller gets its limit once per replica."
    );

    public static void CountedAlone() => Fallbacks.Add(1);
}
