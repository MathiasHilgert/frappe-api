using System.Diagnostics.Metrics;
using Frappe.Audit.Domain.Retention;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Audit.Application;

/// <summary>The module's own metrics, and the alerts on them. No label names a person, a thing or a tenant.</summary>
[Alert(
    "FrappeAuditSealBroken",
    "The audit is not what was sealed: run verify-audit before anything else is written.",
    Grows = "frappe.audit.seal.broken",
    Window = "1h",
    Severity = AlertSeverity.Page
)]
// The moment and not its age: the job runs in one replica at a time, and what the others remember is older. With no moment at
// all it is told only where jobs already ran when the first one was due: a new installation has not had its first night.
[Alert(
    "FrappeAuditUnverified",
    "Nobody has found the audit whole for more than a day and a half.",
    Expression = """
        time() - max(last_over_time(frappe_audit_seal_verified_seconds[7d])) > 129600
          or absent_over_time(frappe_audit_seal_verified_seconds[7d])
            and on() count(last_over_time(frappe_platform_job_ticks_total[2h] offset 26h))
        """,
    For = "1h"
)]
[Alert(
    "FrappeAuditUnsealed",
    "What was written in the audit in the last three hours is in no seal.",
    Expression = """
        time() - max(last_over_time(frappe_audit_seal_sealed_seconds[7d])) > 10800
          or absent_over_time(frappe_audit_seal_sealed_seconds[7d])
            and on() count(last_over_time(frappe_platform_job_ticks_total[2h] offset 3h))
        """,
    For = "10m"
)]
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

    private static readonly Gauge<long> LastSealed = Meter.CreateGauge<long>(
        "frappe.audit.seal.sealed",
        unit: "s",
        description: "Everything written before this moment is in a seal of the audit, in seconds since 1970."
    );

    private static readonly Gauge<long> LastVerified = Meter.CreateGauge<long>(
        "frappe.audit.seal.verified",
        unit: "s",
        description: "The last moment the audit was found as it was sealed, in seconds since 1970."
    );

    /// <summary>All of it was found as it was sealed.</summary>
    public static void Verified(DateTimeOffset at) => LastVerified.Record(at.ToUnixTimeSeconds());

    public static void Sealed(DateTimeOffset at) => LastSealed.Record(at.ToUnixTimeSeconds());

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
