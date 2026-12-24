using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>What the audit writes and what it costs. No label names a person, a thing or a tenant.</summary>
internal static class AuditTelemetry
{
    public const string MeterName = "Frappe.Platform.Audit";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> Entries = Meter.CreateCounter<long>(
        "frappe.platform.audit.entries",
        description: "Entries written to the audit, by module, kind and result."
    );

    private static readonly Histogram<double> Write = Meter.CreateHistogram(
        "frappe.platform.audit.write",
        unit: "s",
        description: "Time a unit of work spends on its entry: making it, and writing it with the messages it sends.",
        advice: new InstrumentAdvice<double>
        {
            HistogramBucketBoundaries = [0.0005, 0.001, 0.0025, 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 1],
        }
    );

    private static readonly Histogram<long> Size = Meter.CreateHistogram(
        "frappe.platform.audit.size",
        unit: "By",
        description: "Size of the fields of an entry.",
        advice: new InstrumentAdvice<long>
        {
            HistogramBucketBoundaries = [128, 512, 2048, 8192, 32768, 131072, 1048576],
        }
    );

    /// <summary>Counts an entry once its unit of work is committed.</summary>
    public static void Written(string module, string kind, string result, TimeSpan duration, long bytes)
    {
        KeyValuePair<string, object?> tag = new("frappe.module", module);
        TagList labels = new() { tag, new("frappe.audit.kind", kind), new("frappe.audit.result", result) };
        Entries.Add(1, labels);
        Write.Record(duration.TotalSeconds, tag);
        Size.Record(bytes, tag);
    }
}
