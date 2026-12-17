using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Frappe.Platform.Scheduling;

internal static class JobTelemetry
{
    public const string Name = "Frappe.Platform.Jobs";

    public static readonly ActivitySource Source = new(Name);

    private static readonly Meter Meter = new(Name);

    private static readonly Counter<long> Ticks = Meter.CreateCounter<long>(
        "frappe.platform.job.ticks",
        description: "Ticks in the Jobs host by job and outcome. Alert on failed ones."
    );

    public static void Record(string job, JobOutcome outcome) =>
        Ticks.Add(1, new("frappe.job.name", job), new("frappe.job.outcome", outcome.ToString()));
}
