namespace Frappe.Platform.Triggers;

/// <summary>
/// The buckets of the trigger duration histogram. A latency objective can only be measured at one of them, so the
/// alert generator refuses any other.
/// </summary>
public static class TriggerLatency
{
    public static IReadOnlyList<double> BoundariesInSeconds { get; } =
    [0.005, 0.01, 0.025, 0.05, 0.075, 0.1, 0.15, 0.2, 0.25, 0.3, 0.4, 0.5, 0.75, 1, 1.5, 2, 2.5, 5, 10, 30];
}
