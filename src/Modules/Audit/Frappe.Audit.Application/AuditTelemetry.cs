using System.Diagnostics.Metrics;
using Frappe.Audit.Domain.Retention;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Audit.Application;

/// <summary>The module's own metrics, and the alerts on them. No label names a person, a thing or a tenant.</summary>
[Alert(
    "FrappeAuditLate",
    "The upkeep of the audit is behind: {{ $labels.frappe_audit_upkeep }}.",
    Grows = Behind,
    By = [Upkeep],
    Window = "3h",
    For = "3h"
)]
internal static class AuditTelemetry
{
    public const string MeterName = "Frappe.Audit";

    private const string Behind = "frappe.audit.upkeep.behind";
    private const string Upkeep = "frappe.audit.upkeep";
    private const string Kind = "frappe.audit.kept";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Gauge<long> Size = Meter.CreateGauge<long>(
        "frappe.audit.store.size",
        unit: "By",
        description: "What the audit takes on disk, by what is kept."
    );

    private static readonly Gauge<double> Oldest = Meter.CreateGauge<double>(
        "frappe.audit.store.oldest",
        unit: "s",
        description: "Age of the oldest the audit keeps, by what is kept."
    );

    private static readonly Counter<long> UpkeepBehind = Meter.CreateCounter<long>(
        Behind,
        description: "Runs that left the upkeep of the audit behind: a period that is over and still there, or no room for the month to come. An alert fires when it keeps growing."
    );

    public static void Stored(KeptKind kind, long bytes, TimeSpan oldest)
    {
        KeyValuePair<string, object?> tag = new(Kind, kind.ToString());
        Size.Record(bytes, tag);
        Oldest.Record(oldest.TotalSeconds, tag);
    }

    /// <summary>What a run left undone.</summary>
    public static void Kept(bool isShort, bool isLate)
    {
        if (isShort)
            UpkeepBehind.Add(1, new KeyValuePair<string, object?>(Upkeep, "room"));

        if (isLate)
            UpkeepBehind.Add(1, new KeyValuePair<string, object?>(Upkeep, "purge"));
    }
}
