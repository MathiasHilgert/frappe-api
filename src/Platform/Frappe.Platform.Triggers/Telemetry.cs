using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Frappe.Platform.Triggers;

/// <summary>One span and one set of metrics per trigger run. Labels are bounded: never a tenant or a user.</summary>
internal static class Telemetry
{
    public const string Name = "Frappe.Platform.Triggers";

    public static readonly ActivitySource Source = new(Name);

    private static readonly Meter Meter = new(Name);

    private static readonly Counter<long> Runs = Meter.CreateCounter<long>(
        "frappe.platform.trigger.runs",
        description: "Trigger runs by message, trigger and outcome. A fault is ours: an exception or something unavailable."
    );

    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>(
        "frappe.platform.trigger.duration",
        unit: "s",
        description: "Duration of a trigger run, including retries.",
        tags: null,
        new InstrumentAdvice<double> { HistogramBucketBoundaries = TriggerLatency.BoundariesInSeconds }
    );

    public static void Record(
        TriggerDescriptor descriptor,
        string outcome,
        string? errorCode,
        bool isFault,
        TimeSpan elapsed
    )
    {
        var tags = new TagList
        {
            { "frappe.trigger.kind", descriptor.Kind.ToString() },
            { "frappe.trigger.name", descriptor.Name },
            { "frappe.trigger.module", descriptor.Module ?? "platform" },
            { "frappe.trigger.message", descriptor.Message.Name },
            { "frappe.trigger.outcome", outcome },
            { "frappe.trigger.fault", isFault ? "true" : "false" },
            { "frappe.error.code", errorCode ?? string.Empty },
        };

        Runs.Add(1, tags);
        Duration.Record(elapsed.TotalSeconds, tags);
    }
}
